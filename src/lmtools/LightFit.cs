//////////////////////////////////////////////////////////////////////////////////////
// LightFit.cs - the lightmap-only lights pasm strips (*onlylm), fitted back from a
//   compiled world's lightmaps through LightModel's bake.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// What a compiled world keeps of its bake: the lightmaps, the engine lights that were also
// bake lights (FLight flag 0x200 = APE LIGHTMAP_LIGHT), the static placements. What it
// loses: every *onlylm light (6443 of the 44 sourced worlds' 8879 lights), the ambient light
// (it floors every texel: CLightMapTex::SetMinValue) and the .aid's sky.
//
// The fit, per world:
//   1. texels (LmScene), the kept bake lights' light through the model (known);
//   2. the ambient floor: the per-channel minimum, when enough texels sit on it;
//   3. lights one at a time: the residual's strongest neighbourhood (summed over 8 units),
//      a light tried at heights above it, then moved (Nelder-Mead) to what explains the
//      residual best, its colour by least squares (closed form, >= 0, per channel);
//   4. every so often and at the end, all amplitudes and the sky (horizon/zenith colours:
//      each is linear in the light) refitted together (coordinate descent, >= 0);
//   5. each light's radius: large enough that its cut-off box (5.7 x radius) leaves under
//      half a level, its intensity then from the amplitude (2.85 x radius x intensity).
// Texels within a quantization step of the floor or of saturation are bounds, not values:
// saturated, the light there is at least what shows (counted only while the fit is darker);
// on the floor, at most (counted only while the fit is brighter). Left out, a light whose
// pool saturates was fitted to its fringe alone, and came out at half its brightness.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 3DS port    Created.
// 11/13/26 3DS port    Saturated and floor texels kept as bounds (Mode).
// 12/03/26 3DS port    _Score: the 0.01 start, duplicate lights dropped; the source's ambient as pasm's.
// 12/11/26 lmtools     The data-file reader (LmRecovery's fields, FromStore, FromFile, DecompileWith, SkyAid, SkySplit) and the
//                      lights-file parser (LmApply.ParseLights, Orient, _New) moved to core\Recovery.cs, shared with unpasm.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Unpasm {

	class LmFitLight {
		public int Type = 1;					// 0 spot, 1 omni, 2 directional
		public double X, Y, Z;					// spot, omni: position; directional: the direction light travels
		public double DX, DY, DZ;				// spot: the direction it points
		public double Inner, Outer;				// spot: full cone angles, radians
		public double R;						// spot, omni: radius (an omni's cut-off box is 5.7 R, a spot's 114 R)
		public double[] A = new double[3];		// amplitude per channel: 2.85 x radius x intensity x colour, x 20 for a
												// spot (texel units 0-1)
		public int[] Idx;						// samples it reaches
		public double[] G;						// their geometry: cos x visible / (pi r^2)
		public bool Keep;						// (lmloop -keepin: an input light, left as it is)
	}

	class LightFitter {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		public LmScene S;
		public int N;
		public double[] Px, Py, Pz;
		public double[][] Obs = new double[3][];		// 0-1
		public double[][] Known = new double[3][];		// kept lights' light, 0-1
		public sbyte[][] Mode = new sbyte[3][];		// how a texel counts: OFF, FULL, AT_LEAST, AT_MOST
		public int Overlit;								// texel channels the kept lights alone light far past retail (OFF)
		public const sbyte OFF = 0, FULL = 1, AT_LEAST = 2, AT_MOST = 3;

		// A texel counts fully, or as a bound: AT_LEAST (the light there is at least what shows, so the residual
		// counts only while positive), AT_MOST (only while negative)...
		bool _On( int c, int i, double r ) {
			sbyte m = Mode[c][i];
			return m == FULL || (m == AT_LEAST && r > 0) || (m == AT_MOST && r < 0);
		}
		double _Sq( int c, int i, double r ) { return _On( c, i, r ) ? r * r : 0; }
		public int[] Floor = new int[3];
		public double[] SkyA, SkyB;						// sky geometry (horizon, zenith parts)
		public double[] SkyH = new double[3], SkyZ = new double[3];
		public bool FitSky = true;
		// Suns' directions given (lmfit -suns: found by pasm's own bakes, sun_search.sh), only their colours fitted.
		// The model can't place a sun to the precision pasm needs: its best direction rests on smooth shading,
		// which the indirect light it leaves out biases (Corrosion: 3.4 degrees off, from either side), and 2
		// degrees off moves every long shadow edge (bake RMS 3.6 -> 12)...
		public List<double[]> FixedSuns;
		// The engine's directional lights' directions: a sourced world's lightmap-only sun points exactly along one in
		// 12 of the 30 that have both (and within 0.4-1.7 degrees in 8 more), so a sun found within 3 degrees of one, or
		// explaining no more than 1/0.95 of what it does, is snapped onto it...
		public List<double[]> SunTwins = new List<double[]>();
		public const double SUN_SNAP_DEGREES = 3, SUN_SNAP_SHARE = 0.95;
		bool _bSkyOn;
		public List<LmFitLight> Lights = new List<LmFitLight>();
		public double[][] Res = new double[3][];		// residual: Obs - Known - fitted
		Dictionary<long, List<int>> _Grid = new Dictionary<long, List<int>>();
		const double CELL = 16;
		public double Reach = 200;						// samples a light is fitted to
		public bool Verbose;

		// What a candidate light would take off the error (fGain, over all it reaches) and the share of the residual
		// it explains where it shines (adds at least 2 levels): a light's whole reach can be huge, and in a world of
		// many overlapping lights the share over all of it says nothing...
		double _Share( LmFitLight L, out double fGain ) {
			double fBefore = 0, fAfter = 0, fSB = 0, fSA = 0, fShine = 2.0 / 255, fA = L.A.Max();
			for( int k = 0; k < L.Idx.Length; k++ ) {
				bool bShine = fA * L.G[k] >= fShine;
				for( int c = 0; c < 3; c++ ) {
					int i = L.Idx[k];
					if( Mode[c][i] == OFF ) continue;
					double r = Res[c][i], r2 = r - L.A[c] * L.G[k];
					double e = _Sq( c, i, r ), e2 = _Sq( c, i, r2 );
					fBefore += e; fAfter += e2;
					if( bShine ) { fSB += e; fSA += e2; }
				}
			}
			fGain = fBefore - fAfter;
			return fSB > 0 ? (fSB - fSA) / fSB : 0;
		}

		// Refining against pasm's own bake (lmrefine): what pasm made of the current lights (Rebuilt, 0-1, per sample;
		// Have: found there) stands in for the model's light, so the fit only has to get the change right: Known =
		// rebuilt - the current lights and sky as the model has them, which makes the residual retail - rebuilt at
		// the current amplitudes. Where the rebuild is clamped its light is a bound too: saturated, the rebuild's
		// light is at least what shows (so the residual at most), on its floor at most (the residual at least).
		// Retail on its floor and the rebuild on its floor too stays a bound (AT_MOST): what the texel can't say is
		// how far the two are apart, but light added there still shows as too much. Left out as saying nothing,
		// we01's black ceiling (y 100, 6000 texels) got a magenta omni of intensity 248 under it in round 8, which
		// pasm and the model both baked at 255; the same let we02's sky go to its limit over its dark half.
		// (-satknown: where the rebuild is saturated, what isn't the fitted lights' light (Known) is at least 0; the
		// clamp otherwise makes it as negative as the model's lights go over, so a light lighting a black texel 20
		// times over is taken down a twentieth. Off: it weighs every texel near a bright light by how far the
		// model's 1 / r^2 goes past 255, not by what shows (we01: the error before refitting 4800 -> 55000).)
		public static bool LooseDark;		// (lmrefine -loosedark: the dark bound as it was, for comparing)
		public static bool SatKnown;
		public static bool FloorBound;		// (-floorbound: dark rebuilt texels as bounds even with no ambient floor)
		HashSet<LmFitLight> _OnSurface = new HashSet<LmFitLight>();	// (lights Refit leaves: see InitRefine)
		public void InitRefine( double[][] Rebuilt, bool[] Have, List<LmFitLight> Current, double[] SkyH0, double[] SkyZ0 ) {
			Lights = new List<LmFitLight>();
			foreach( LmFitLight L in Current ) {
				if( L.Type == 2 ) _DirGeometry( L.X, L.Y, L.Z, Enumerable.Range( 0, N ).ToList(), out L.Idx, out L.G );
				else if( L.Type == 0 ) {
					double H = 114 * L.R;
					List<int> Box = _Near( L.X, L.Y, L.Z, H * Math.Sqrt( 3 ) ).Where( i => Math.Abs( Px[i] - L.X ) < H && Math.Abs( Py[i] - L.Y ) < H && Math.Abs( Pz[i] - L.Z ) < H ).ToList();
					_SpotGeometry( L, Box, out L.Idx, out L.G );
				} else {
					double H = 5.7 * L.R;
					List<int> Box = _Near( L.X, L.Y, L.Z, H * Math.Sqrt( 3 ) ).Where( i => Math.Abs( Px[i] - L.X ) < H && Math.Abs( Py[i] - L.Y ) < H && Math.Abs( Pz[i] - L.Z ) < H ).ToList();
					_Geometry( L.X, L.Y, L.Z, Box, out L.Idx, out L.G );
				}
				Lights.Add( L );
				// (a light from before the hot guard, within LIGHT_CLEARANCE of a texel, keeps its amplitude: Research 2's
				// round-34 file has a cluster of them on a floor at ~0, and a refit that revived them made a texel
				// thousands of times too bright (model error 800 -> 5e7))
				if( _OnTexel( L ) ) _OnSurface.Add( L );
			}
			SkyH = SkyH0 != null ? (double[])SkyH0.Clone() : new double[3];
			SkyZ = SkyZ0 != null ? (double[])SkyZ0.Clone() : new double[3];
			for( int c = 0; c < 3; c++ ) {
				int q = c == 1 ? 4 : 8;
				bool[] Sat = new bool[N];
				for( int i = 0; i < N; i++ ) {
					int b = (int)Math.Round( Rebuilt[c][i] * 255 );
					sbyte m = Mode[c][i];
					if( !Have[i] ) m = OFF;
					else if( b >= 255 - q ) { m = m == FULL || m == AT_MOST ? AT_MOST : OFF; Sat[i] = true; }
					// (with no ambient floor a dark rebuilt texel is its light, exactly, not a bound: we01's sun-only bake has
					// 70% of its texels at 2, and as bounds they let the first lights in at intensities of 15-196, over-lighting
					// them for free (the bake 60 -> 100). -floorbound: as before)
					else if( Floor[c] == 0 && !FloorBound ) { }
					else if( b <= Floor[c] + q && !LooseDark ) m = m == FULL || m == AT_LEAST ? AT_LEAST : m;
					else if( b <= Floor[c] + q ) m = m == FULL || m == AT_LEAST ? AT_LEAST : OFF;
					Mode[c][i] = m;
					Known[c][i] = Rebuilt[c][i] - SkyH[c] * SkyA[i] - SkyZ[c] * SkyB[i];
				}
				foreach( LmFitLight L in Lights ) for( int k = 0; k < L.Idx.Length; k++ ) Known[c][L.Idx[k]] -= L.A[c] * L.G[k];
				if( SatKnown ) for( int i = 0; i < N; i++ ) if( Sat[i] && Known[c][i] < 0 ) Known[c][i] = 0;
			}
			_Residual();
		}

		// One round of refinement: every amplitude and the sky re-solved (a step of Damping toward the solution, as
		// pasm's indirect light grows with the direct), then lights added where retail is still brighter...
		public double Damping = 1.0;
		public double SecsRefit, SecsSearch;		// (the last Refine's time in each part)
		public long SearchSamples;					// (texels scored by the searches' candidates: their rays, at most)
		public int Refine( int nMaxNew, double fStop ) {
			DateTime t0 = DateTime.Now;
			List<double[]> A0 = Lights.Select( l => (double[])l.A.Clone() ).ToList();
			double[] H0 = (double[])SkyH.Clone(), Z0 = (double[])SkyZ.Clone();
			_bSkyOn = FitSky;
			Refit( 20 );
			SecsRefit = (DateTime.Now - t0).TotalSeconds;
			t0 = DateTime.Now;
			for( int k = 0; k < Lights.Count; k++ ) for( int c = 0; c < 3; c++ ) Lights[k].A[c] = A0[k][c] + Damping * (Lights[k].A[c] - A0[k][c]);
			for( int c = 0; c < 3; c++ ) { SkyH[c] = H0[c] + Damping * (SkyH[c] - H0[c]); SkyZ[c] = Z0[c] + Damping * (SkyZ[c] - Z0[c]); }
			_Residual();
			int nFirst = Lights.Count;
			HashSet<int> Tried = new HashSet<int>();
			int nFails = 0;
			double fMinGain = MinGain * Error();
			while( Lights.Count - nFirst < nMaxNew ) {
				double fSeed;
				LmFitLight L = FindOne( Tried, out fSeed );
				if( L == null || fSeed < fStop ) break;
				_CapHot( L );
				double fGain, fShare = _Share( L, out fGain );
				if( L.G.Length == 0 || L.A.Max() * L.G.Max() < fStop * 0.5 || fGain < fMinGain || fShare < LocalShare || _TooClose( L ) ) {
					if( Verbose ) Console.WriteLine( string.Format( IC, "    rejected at ({0:0.#}, {1:0.#}, {2:0.#}): seed {3:0.0}, peak {4:0.0}, gain {5:0.000} (min {6:0.000}), local share {7:0.00}", L.X, L.Y, L.Z, fSeed * 255, L.G.Length > 0 ? L.A.Max() * L.G.Max() * 255 : 0, fGain, fMinGain, fShare ) );
					if( ++nFails > 30 ) break; continue;
				}
				nFails = 0;
				for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] -= L.A[c] * L.G[k];
				Lights.Add( L );
			}
			SecsSearch = (DateTime.Now - t0).TotalSeconds;
			t0 = DateTime.Now;
			Refit( 10 );
			SecsRefit += (DateTime.Now - t0).TotalSeconds;
			_bSkyOn = false;
			Lights.RemoveAll( l => !l.Keep && (l.G.Length == 0 || l.A.Max() * l.G.Max() * 255 < 0.5) );
			return Lights.Count - nFirst;
		}

		static long _Key( int x, int y, int z ) { return ((long)(x & 0x1fffff) << 42) | ((long)(y & 0x1fffff) << 21) | (long)(z & 0x1fffff); }

		public LightFitter( LmScene Scene, List<LmLight> Kept ) {
			S = Scene;
			N = S.Samples.Count;
			Px = new double[N]; Py = new double[N]; Pz = new double[N];
			for( int c = 0; c < 3; c++ ) { Obs[c] = new double[N]; Known[c] = new double[N]; Mode[c] = new sbyte[N]; Res[c] = new double[N]; }
			for( int i = 0; i < N; i++ ) {
				LmSample s = S.Samples[i];
				Px[i] = s.X; Py[i] = s.Y; Pz[i] = s.Z;
				Obs[0][i] = s.R / 255.0; Obs[1][i] = s.G / 255.0; Obs[2][i] = s.B / 255.0;
				List<int> L;
				int cx = (int)Math.Floor( s.X / CELL ), cy = (int)Math.Floor( s.Y / CELL ), cz = (int)Math.Floor( s.Z / CELL );
				long k = _Key( cx, cy, cz );
				if( !_Grid.TryGetValue( k, out L ) ) _Grid[k] = L = new List<int>();
				L.Add( i );
				_gx0 = Math.Min( _gx0, cx ); _gx1 = Math.Max( _gx1, cx ); _gy0 = Math.Min( _gy0, cy ); _gy1 = Math.Max( _gy1, cy ); _gz0 = Math.Min( _gz0, cz ); _gz1 = Math.Max( _gz1, cz );
			}
			// The ambient floor: the lowest value at least 1% of a channel's texels hold (the lightmaps are 5/6/5
			// bits, so it shows quantized, with a few texels of compression noise under it)...
			for( int c = 0; c < 3; c++ ) {
				int[] H = new int[256];
				foreach( LmSample s in S.Samples ) H[c == 0 ? s.R : c == 1 ? s.G : s.B]++;
				int nMin = 0, nBelow = 0;
				while( nMin < 255 && H[nMin] < N / 100 ) { nBelow += H[nMin]; nMin++; }
				Floor[c] = nMin < 128 && nBelow < N / 50 ? nMin : 0;
			}
			Parallel.For( 0, N, i => {
				double[] rgb = new double[3];
				foreach( LmLight L in Kept ) S.Direct( S.Samples[i], L, rgb, true );
				for( int c = 0; c < 3; c++ ) Known[c][i] = rgb[c];
			} );
			int nOverlit = 0;
			for( int c = 0; c < 3; c++ ) for( int i = 0; i < N; i++ ) {
				// (within a quantization step of saturation or of the floor, a bound: 8 for red/blue, 4 for green)
				int o = (int)Math.Round( Obs[c][i] * 255 ), q = c == 1 ? 4 : 8;
				Mode[c][i] = o >= 255 - q ? AT_LEAST : o <= Floor[c] + q ? AT_MOST : FULL;
				// (where the kept bake lights alone light a texel more than half the range past what shows, the model
				// is wrong there, and no light added can fix it: we06's lamp, 20 units over the floor, put ~40 x
				// saturation on 21 texels retail has at 144, which outweighed everything else in the error)
				if( Known[c][i] - Obs[c][i] > 0.5 ) { Mode[c][i] = OFF; nOverlit++; }
			}
			Overlit = nOverlit;
			// Sky geometry: each direction's cos x visible / 26, split into its horizon (1 - y) and zenith (y) parts...
			SkyA = new double[N]; SkyB = new double[N];
			Parallel.For( 0, N, i => {
				double[] h = { 1, 0, 0 }, z = { 0, 1, 0 }, rgb = new double[3];
				S.Sky( S.Samples[i], h, z, 1.0, rgb, true );
				SkyA[i] = rgb[0]; SkyB[i] = rgb[1];
			} );
			_Residual();
		}

		void _Residual() {
			for( int c = 0; c < 3; c++ ) for( int i = 0; i < N; i++ ) Res[c][i] = Obs[c][i] - Known[c][i] - SkyH[c] * SkyA[i] - SkyZ[c] * SkyB[i];
			foreach( LmFitLight L in Lights ) for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] -= L.A[c] * L.G[k];
		}

		public double Error() {
			double e = 0;
			for( int c = 0; c < 3; c++ ) for( int i = 0; i < N; i++ ) e += _Sq( c, i, Res[c][i] );
			return e;
		}

		// The samples within r of a point. The cube of cells is clipped to the occupied cells' bounds, and walked through
		// the occupied cells themselves when it's still bigger than them: a light whose reach is the whole world (its
		// amplitude huge) otherwise looked up every cell of a cube thousands of units on a side, one at a time (we05's
		// round-10 refinement sat 36 minutes in one, on one core)...
		int _gx0 = int.MaxValue, _gx1 = int.MinValue, _gy0 = int.MaxValue, _gy1 = int.MinValue, _gz0 = int.MaxValue, _gz1 = int.MinValue;
		List<int> _Near( double x, double y, double z, double r ) {
			List<int> L = new List<int>();
			if( double.IsNaN( x + y + z + r ) || double.IsInfinity( x + y + z + r ) ) return L;
			double fx0 = Math.Max( _gx0, Math.Floor( (x - r) / CELL ) ), fx1 = Math.Min( _gx1, Math.Floor( (x + r) / CELL ) );
			double fy0 = Math.Max( _gy0, Math.Floor( (y - r) / CELL ) ), fy1 = Math.Min( _gy1, Math.Floor( (y + r) / CELL ) );
			double fz0 = Math.Max( _gz0, Math.Floor( (z - r) / CELL ) ), fz1 = Math.Min( _gz1, Math.Floor( (z + r) / CELL ) );
			if( fx0 > fx1 || fy0 > fy1 || fz0 > fz1 ) return L;
			int x0 = (int)fx0, x1 = (int)fx1, y0 = (int)fy0, y1 = (int)fy1, z0 = (int)fz0, z1 = (int)fz1;
			double r2 = r * r;
			Action<List<int>> Take = C => {
				foreach( int i in C ) {
					double dx = Px[i] - x, dy = Py[i] - y, dz = Pz[i] - z;
					if( dx * dx + dy * dy + dz * dz <= r2 ) L.Add( i );
				}
			};
			if( (double)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1) > _Grid.Count ) {
				foreach( List<int> C in _Grid.Values ) Take( C );
				return L;
			}
			for( int a = x0; a <= x1; a++ ) for( int b = y0; b <= y1; b++ ) for( int d = z0; d <= z1; d++ ) {
				List<int> C;
				if( _Grid.TryGetValue( _Key( a, b, d ), out C ) ) Take( C );
			}
			return L;
		}

		// A light's geometry at the given samples (cos x visible / (pi r^2), unit attenuation)...
		void _Geometry( double x, double y, double z, List<int> Cand, out int[] Idx, out double[] G ) {
			double[] g = new double[Cand.Count];
			Parallel.For( 0, Cand.Count, k => {
				LmSample s = S.Samples[Cand[k]];
				double vx = x - s.X, vy = y - s.Y, vz = z - s.Z, r2 = vx * vx + vy * vy + vz * vz;
				if( r2 < 1e-6 ) return;
				double r = Math.Sqrt( r2 ), c = (vx * s.NX + vy * s.NY + vz * s.NZ) / r;
				if( c <= 0 ) return;
				double tr = S.Through( s, vx, vy, vz, 0.001, 1.0 );
				if( tr <= 0 ) return;
				g[k] = c / (Math.PI * r2) * tr;
			} );
			int n = g.Count( v => v > 0 );
			Idx = new int[n]; G = new double[n];
			int j = 0;
			for( int k = 0; k < Cand.Count; k++ ) if( g[k] > 0 ) { Idx[j] = Cand[k]; G[j] = g[k]; j++; }
		}

		// How much a light with this geometry would take off the residual (best amplitudes, >= 0)...
		// (with Tint < 1 a lamp's or spot's colour is its best one pulled toward its own grey, keeping its brightness: each
		// channel's distance from the mean of the three kept at Tint; bFree for suns. Free, the fit made we14's white lamps
		// out of stacks of pure red, blue and yellow lights (31% of its 87 lights under 0.15 min/max colour; the designers'
		// real lights 5%), which add up to white only where they overlap evenly)
		double _Gain( int[] Idx, double[] G, double[] A, bool bFree = false ) {
			double[] u = new double[3], sgr = new double[3], sgg = new double[3];
			for( int c = 0; c < 3; c++ ) {
				for( int k = 0; k < Idx.Length; k++ ) {
					if( !_On( c, Idx[k], Res[c][Idx[k]] ) ) continue;
					sgr[c] += G[k] * Res[c][Idx[k]]; sgg[c] += G[k] * G[k];
				}
				u[c] = sgg[c] > 0 && sgr[c] > 0 ? sgr[c] / sgg[c] : 0;
			}
			bool bPulled = !bFree && (Tint < 1 || SatFloor > 0);
			if( !bFree && Tint < 1 ) _PullTint( u );
			if( !bFree && SatFloor > 0 ) _FloorSat( u );
			double fGain = 0;
			for( int c = 0; c < 3; c++ ) {
				if( A != null ) A[c] = u[c];
				fGain += !bPulled ? u[c] * sgr[c] : 2 * u[c] * sgr[c] - u[c] * u[c] * sgg[c];
			}
			return fGain;
		}

		// lm* -tint t: how much of a fitted lamp's or spot's colour is kept, as each channel's distance from the mean of its
		// three (1 = free, as before). Research 2 fitted from nothing (11/21): free, its lamps' colours sit a median 0.023
		// (in colour / sum) from the nearest real light's; at 0.4, 0.058, the model's error 11.4 -> 12.5: it greys the many
		// real tinted lamps too. -satfloor is the rule to use...
		public static double Tint = 1;
		static void _PullTint( double[] a ) {
			double m = (a[0] + a[1] + a[2]) / 3;
			for( int c = 0; c < 3; c++ ) a[c] = Math.Max( 0, m + Tint * (a[c] - m) );
		}

		// lm* -satfloor q: no channel of a fitted lamp or spot under q x its brightest (0 = free, as before). 95% of the
		// designers' 8731 lights are at 0.15 or more; the 5% under it are coloured effect lights, not lamps...
		public static double SatFloor = 0;
		static bool _FloorSat( double[] a ) {
			double m = Math.Max( a[0], Math.Max( a[1], a[2] ) ) * SatFloor;
			bool b = false;
			for( int c = 0; c < 3; c++ ) if( a[c] < m ) { a[c] = m; b = true; }
			return b;
		}

		// The strongest residual neighbourhood: per sample, the residual luminance averaged over samples within 8
		// units (every 8th sample tried as a seed)...
		int _Seed( HashSet<int> Tried, out double fBest ) {
			double[] Lum = new double[N];
			for( int i = 0; i < N; i++ ) {
				double l = 0; int n = 0;
				for( int c = 0; c < 3; c++ ) if( _On( c, i, Res[c][i] ) ) { l += Res[c][i]; n++; }
				Lum[i] = n > 0 ? l / n : 0;
			}
			object Lock = new object();
			double fB = 0; int nB = -1;
			Parallel.For( 0, (N + 7) / 8, j => {
				int i = j * 8;
				if( Lum[i] <= 0 || Tried.Contains( i ) ) return;
				List<int> L = _Near( Px[i], Py[i], Pz[i], 8 );
				double fSum = 0;
				foreach( int k in L ) fSum += Lum[k];
				fSum /= Math.Max( 1, L.Count );
				lock( Lock ) { if( fSum > fB ) { fB = fSum; nB = i; } }
			} );
			fBest = fB;
			return nB;
		}

		// One light at the strongest residual neighbourhood: an omni, or a spot where one explains clearly more (a
		// spot has four more parameters). Spots are tried only where the omni leaves most of the residual it shines
		// on: a pool of light with a sharp edge (a street lamp's) is what an omni can't make...
		public bool FitSpots = true;
		public const double SPOT_PREFER = 1.2, SPOT_TRY_SHARE = 0.5;
		public LmFitLight FindOne( HashSet<int> Tried, out double fSeedLevel ) {
			int nSeed = _Seed( Tried, out fSeedLevel );
			if( nSeed < 0 ) return null;
			Tried.Add( nSeed );
			LmFitLight L = _OmniAt( nSeed );
			if( FitSpots ) {
				double fGainO, fShareO = _Share( L, out fGainO );
				if( fShareO < SPOT_TRY_SHARE ) {
					LmFitLight Sp = _SpotAt( nSeed );
					double fGainS;
					if( Sp != null && Sp.G.Length > 0 ) {
						_Share( Sp, out fGainS );
						if( fGainS > fGainO * SPOT_PREFER ) L = Sp;
					}
				}
			}
			return L;
		}

		// Every ThinSearch-th of the texels near a seed: a candidate light's searches (heights, Nelder-Mead) score it on
		// these, the one found then gets its geometry on all of them. Scoring every texel was most of a refine round
		// (each candidate traces a shadow ray to each texel it reaches, a hundred-odd candidates a light)...
		public static int ThinSearch = 4;
		// (and fewer further from the seed, with lmrefine -thinfar n: every 2nd of those past THIN_NEAR units, every n-th
		// past THIN_MID. A light's unit geometry there is under 1 / (pi 128^2), so they hardly move its score: we01 round
		// 4 -> 5 with n = 8 scored 559 M texels instead of 1524 M, model error 4273 vs 4297 (all of them: 4268), but the
		// search took only 14% less time. Not yet checked in pasm's bake, so 1 (the same thinning everywhere) for now)
		public static int ThinFar = 1;
		const double THIN_NEAR = 64, THIN_MID = 128;
		List<int> _Thin( List<int> Cand, LmSample s ) {
			if( ThinSearch <= 1 && ThinFar <= 1 ) return Cand;
			if( ThinFar <= 1 ) {
				List<int> U = new List<int>( Cand.Count / ThinSearch + 1 );
				for( int i = 0; i < Cand.Count; i += ThinSearch ) U.Add( Cand[i] );
				return U;
			}
			int n0 = Math.Max( 1, ThinSearch ), n1 = n0 * 2, n2 = n0 * Math.Max( 2, ThinFar );
			List<int> L = new List<int>( Cand.Count / n0 + 1 );
			foreach( int i in Cand ) {
				double dx = Px[i] - s.X, dy = Py[i] - s.Y, dz = Pz[i] - s.Z, d2 = dx * dx + dy * dy + dz * dz;
				int n = d2 < THIN_NEAR * THIN_NEAR ? n0 : d2 < THIN_MID * THIN_MID ? n1 : n2;
				if( i % n == 0 ) L.Add( i );
			}
			return L;
		}

		// An omni: from the seed, heights tried, then Nelder-Mead on the position...
		LmFitLight _OmniAt( int nSeed ) {
			LmSample s = S.Samples[nSeed];
			List<int> Cand = _Near( s.X, s.Y, s.Z, Reach + 64 ), Fast = _Thin( Cand, s );
			Func<double[], double> Cost = p => {
				// (kept within reach of its seed)
				double ex = p[0] - s.X, ey = p[1] - s.Y, ez = p[2] - s.Z;
				if( ex * ex + ey * ey + ez * ez > Reach * Reach * 0.25 ) return 0;
				if( _TooClose( p[0], p[1], p[2] ) ) return 0;
				int[] I; double[] G;
				SearchSamples += Fast.Count;
				_Geometry( p[0], p[1], p[2], Fast, out I, out G );
				return -_Gain( I, G, null );
			};
			double[] Best = null; double fBestCost = 0;
			foreach( double h in new double[] { 2, 4, 8, 16, 32, 64 } ) {
				double[] p = { s.X + s.NX * h, s.Y + s.NY * h, s.Z + s.NZ * h };
				double f = Cost( p );
				if( Best == null || f < fBestCost ) { Best = p; fBestCost = f; }
			}
			double fH = Math.Max( 2, Math.Sqrt( (Best[0] - s.X) * (Best[0] - s.X) + (Best[1] - s.Y) * (Best[1] - s.Y) + (Best[2] - s.Z) * (Best[2] - s.Z) ) );
			Best = _NelderMead( Cost, Best, fH * 0.5, 50, ref fBestCost );
			LmFitLight L = new LmFitLight { X = Best[0], Y = Best[1], Z = Best[2] };
			_Geometry( L.X, L.Y, L.Z, Cand, out L.Idx, out L.G );
			_Gain( L.Idx, L.G, L.A );
			return _Finish( L );
		}

		// A spot's geometry at the given samples (cos x visible x the cone's ramp / (pi r^2), unit attenuation): pasm's
		// ramp is (cos a - cos(outer / 2)) / (cos(inner / 2) - cos(outer / 2)), clamped to 0-1...
		void _SpotGeometry( LmFitLight L, List<int> Cand, out int[] Idx, out double[] G ) {
			double co = Math.Cos( L.Outer * 0.5 ), ci = Math.Cos( L.Inner * 0.5 ), fInv = ci - co > 1e-9 ? 1.0 / (ci - co) : 1e9;
			double[] g = new double[Cand.Count];
			Parallel.For( 0, Cand.Count, k => {
				LmSample s = S.Samples[Cand[k]];
				double vx = L.X - s.X, vy = L.Y - s.Y, vz = L.Z - s.Z, r2 = vx * vx + vy * vy + vz * vz;
				if( r2 < 1e-6 ) return;
				double r = Math.Sqrt( r2 ), c = (vx * s.NX + vy * s.NY + vz * s.NZ) / r;
				if( c <= 0 ) return;
				double fRamp = (-(vx * L.DX + vy * L.DY + vz * L.DZ) / r - co) * fInv;
				if( fRamp <= 0 ) return;
				if( fRamp > 1 ) fRamp = 1;
				double tr = S.Through( s, vx, vy, vz, 0.001, 1.0 );
				if( tr <= 0 ) return;
				g[k] = c * fRamp / (Math.PI * r2) * tr;
			} );
			int n = g.Count( v => v > 0 );
			Idx = new int[n]; G = new double[n];
			int j = 0;
			for( int k = 0; k < Cand.Count; k++ ) if( g[k] > 0 ) { Idx[j] = Cand[k]; G[j] = g[k]; j++; }
		}

		// A spot: aimed at the seed from heights above it with cones of several widths, then Nelder-Mead on all of
		// it (position; the aim, turned off the seed about two axes; the outer angle; inner / outer)...
		LmFitLight _SpotAt( int nSeed ) {
			LmSample s = S.Samples[nSeed];
			List<int> Cand = _Near( s.X, s.Y, s.Z, Reach + 64 ), Fast = _Thin( Cand, s );
			Func<double[], LmFitLight> Make = p => {
				double dx = s.X - p[0], dy = s.Y - p[1], dz = s.Z - p[2], n = Math.Sqrt( dx * dx + dy * dy + dz * dz );
				if( n < 1e-6 ) return null;
				dx /= n; dy /= n; dz /= n;
				double ux, uy, uz;
				if( Math.Abs( dy ) < 0.9 ) { ux = -dz; uy = 0; uz = dx; } else { ux = 0; uy = dz; uz = -dy; }
				double fU = Math.Sqrt( ux * ux + uy * uy + uz * uz );
				ux /= fU; uy /= fU; uz /= fU;
				double vx = dy * uz - dz * uy, vy = dz * ux - dx * uz, vz = dx * uy - dy * ux;
				double ta = Math.Tan( Math.Max( -1.2, Math.Min( 1.2, p[3] ) ) ), tb = Math.Tan( Math.Max( -1.2, Math.Min( 1.2, p[4] ) ) );
				double ex = dx + ta * ux + tb * vx, ey = dy + ta * uy + tb * vy, ez = dz + ta * uz + tb * vz, e = Math.Sqrt( ex * ex + ey * ey + ez * ez );
				LmFitLight L = new LmFitLight { Type = 0, X = p[0], Y = p[1], Z = p[2], DX = ex / e, DY = ey / e, DZ = ez / e };
				L.Outer = Math.Max( 0.05, Math.Min( 3.0, p[5] ) );
				L.Inner = L.Outer * Math.Max( 0, Math.Min( 0.98, p[6] ) );
				return L;
			};
			Func<double[], double> Cost = p => {
				double ex = p[0] - s.X, ey = p[1] - s.Y, ez = p[2] - s.Z;
				if( ex * ex + ey * ey + ez * ez > Reach * Reach * 0.25 ) return 0;
				if( _TooClose( p[0], p[1], p[2] ) ) return 0;
				LmFitLight L = Make( p );
				if( L == null ) return 0;
				int[] I; double[] G;
				SearchSamples += Fast.Count;
				_SpotGeometry( L, Fast, out I, out G );
				return -_Gain( I, G, null );
			};
			double[] Best = null; double fBestCost = 0;
			foreach( double h in new double[] { 8, 16, 32, 64, 128 } ) foreach( double fOuter in new double[] { 0.7, 1.2, 1.8, 2.4 } ) {
				double[] p = { s.X + s.NX * h, s.Y + s.NY * h, s.Z + s.NZ * h, 0, 0, fOuter, 0.5 };
				double f = Cost( p );
				if( Best == null || f < fBestCost ) { Best = p; fBestCost = f; }
			}
			if( fBestCost >= 0 ) return null;
			double fH = Math.Max( 4, Math.Sqrt( (Best[0] - s.X) * (Best[0] - s.X) + (Best[1] - s.Y) * (Best[1] - s.Y) + (Best[2] - s.Z) * (Best[2] - s.Z) ) );
			// (Nelder-Mead takes one step size: the angles and cone are scaled to it)
			double fK = fH * 0.5;
			Func<double[], double[]> Unscale = q => new[] { q[0], q[1], q[2], q[3] * 0.15 / fK, q[4] * 0.15 / fK, q[5] * 0.25 / fK, q[6] * 0.2 / fK };
			Func<double[], double[]> Scale = p => new[] { p[0], p[1], p[2], p[3] * fK / 0.15, p[4] * fK / 0.15, p[5] * fK / 0.25, p[6] * fK / 0.2 };
			double[] q1 = _NelderMead( q => Cost( Unscale( q ) ), Scale( Best ), fK, 120, ref fBestCost );
			LmFitLight Sp = Make( Unscale( q1 ) );
			if( Sp == null ) return null;
			_SpotGeometry( Sp, Cand, out Sp.Idx, out Sp.G );
			_Gain( Sp.Idx, Sp.G, Sp.A );
			return _FinishSpot( Sp );
		}

		// A spot with its whole reach: out to where its light falls under half a level (the radius then puts the
		// cut-off box, 114 R, there), geometry over that, amplitude again (twice)...
		LmFitLight _FinishSpot( LmFitLight L ) {
			for( int k = 0; k < 2; k++ ) {
				double D = Math.Max( 1, Math.Sqrt( Math.Max( 0, L.A.Max() ) * 255 / (0.5 * Math.PI) ) );
				L.R = Math.Max( 1.0, D / 114 );
				_SpotGeometry( L, _Near( L.X, L.Y, L.Z, D ), out L.Idx, out L.G );
				_Gain( L.Idx, L.G, L.A );
			}
			return L;
		}

		// An omni at p with its whole reach: radius from the amplitude, geometry over its cut-off box, amplitude
		// again (twice)...
		LmFitLight _Finish( LmFitLight L ) {
			for( int k = 0; k < 2; k++ ) {
				L.R = _RadiusFor( L.A.Max() );
				double H = 5.7 * L.R;
				List<int> Box = _Near( L.X, L.Y, L.Z, H * Math.Sqrt( 3 ) ).Where( i => Math.Abs( Px[i] - L.X ) < H && Math.Abs( Py[i] - L.Y ) < H && Math.Abs( Pz[i] - L.Z ) < H ).ToList();
				_Geometry( L.X, L.Y, L.Z, Box, out L.Idx, out L.G );
				_Gain( L.Idx, L.G, L.A );
			}
			return L;
		}

		// Lights at given positions (the compiled world's engine lights: most lightmap-only lights have an engine twin
		// beside them), taken greedily by what each explains (lazy: a gain only falls as others are taken), while
		// one explains at least fMinShare of the error there was...
		// lmrefine -relocate x0 y0 z0 x1 y1 z1 [-relocstep f]: every omni inside the box (not Keep) moved to where it explains the
		// residual best: its own light taken out, Nelder-Mead on its place (start where it is, step f, default 1), its radius kept,
		// its colour and amplitude solved at each place (the colour floor applies), places closer than Clearance to a texel
		// refused; then its light put back at the best place. Scored on every 4th texel of its reach and every texel within 8
		// units (the small panels next to it). we10's gap lamps saturated slanted panels 3 units in front of them (11/22)...
		public static int RelocPasses = 1;	// (-relocpasses n: the whole box again n times, the step halved each pass)
		public int Relocate( double[] Box, double fStep0, out List<string> Moves ) {
			Moves = new List<string>();
			int nMoved = 0;
			for( int nPass = 0; nPass < Math.Max( 1, RelocPasses ); nPass++ )
			foreach( LmFitLight L in Lights.ToList() ) {
				double fStep = fStep0 / (1 << nPass);
				if( L.Type != 1 || L.Keep || _OnSurface.Contains( L ) ) continue;
				if( L.X < Box[0] || L.X > Box[3] || L.Y < Box[1] || L.Y > Box[4] || L.Z < Box[2] || L.Z > Box[5] ) continue;
				for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] += L.A[c] * L.G[k];
				double H = 5.7 * L.R;
				Func<double, double, double, List<int>> Reach = ( x, y, z ) => _Near( x, y, z, H * Math.Sqrt( 3 ) ).Where( i => Math.Abs( Px[i] - x ) < H && Math.Abs( Py[i] - y ) < H && Math.Abs( Pz[i] - z ) < H ).ToList();
				Func<double[], double> Cost = p => {
					if( _TooClose( p[0], p[1], p[2] ) ) return 0;
					List<int> Cand = Reach( p[0], p[1], p[2] );
					List<int> Fast = new List<int>( Cand.Count / 4 + 64 );
					foreach( int i in Cand ) {
						double dx = Px[i] - p[0], dy = Py[i] - p[1], dz = Pz[i] - p[2];
						if( i % 4 == 0 || dx * dx + dy * dy + dz * dz < 64 ) Fast.Add( i );
					}
					int[] I; double[] G;
					_Geometry( p[0], p[1], p[2], Fast, out I, out G );
					return -_Gain( I, G, null );
				};
				double[] P0 = { L.X, L.Y, L.Z };
				double fBest = Cost( P0 ), f0 = fBest;
				double[] P = _NelderMead( Cost, P0, fStep, 60, ref fBest );
				if( fBest < f0 ) { L.X = P[0]; L.Y = P[1]; L.Z = P[2]; nMoved++; }
				_Geometry( L.X, L.Y, L.Z, Reach( L.X, L.Y, L.Z ), out L.Idx, out L.G );
				_Gain( L.Idx, L.G, L.A );
				for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] -= L.A[c] * L.G[k];
				Moves.Add( string.Format( IC, "({0:0.##}, {1:0.##}, {2:0.##}) -> ({3:0.##}, {4:0.##}, {5:0.##}), gain {6:0.###} -> {7:0.###}", P0[0], P0[1], P0[2], L.X, L.Y, L.Z, -f0, -fBest ) );
			}
			return nMoved;
		}

		public int TryAt( List<Vec3> Pos, double fMinShare ) {
			double fE0 = Error();
			var Gain = new Dictionary<int, double>();
			Func<int, LmFitLight> Local = k => {
				Vec3 p = Pos[k];
				LmFitLight L = new LmFitLight { X = p.X, Y = p.Y, Z = p.Z };
				_Geometry( L.X, L.Y, L.Z, _Near( L.X, L.Y, L.Z, Reach ), out L.Idx, out L.G );
				return L;
			};
			for( int k = 0; k < Pos.Count; k++ ) { LmFitLight L = Local( k ); Gain[k] = _Gain( L.Idx, L.G, null ); }
			int nTaken = 0;
			while( Gain.Count > 0 ) {
				int nTop = Gain.OrderByDescending( kv => kv.Value ).First().Key;
				if( Gain[nTop] < fMinShare * fE0 ) break;
				LmFitLight L = Local( nTop );
				double g = _Gain( L.Idx, L.G, L.A );
				double fNext = Gain.Where( kv => kv.Key != nTop ).Select( kv => kv.Value ).DefaultIfEmpty( 0 ).Max();
				if( g < fNext ) { Gain[nTop] = g; continue; }
				Gain.Remove( nTop );
				if( g < fMinShare * fE0 ) continue;
				_Finish( L );
				if( L.G.Length == 0 || L.A.Max() <= 0 ) continue;
				Lights.Add( L );
				for( int i = 0; i < L.Idx.Length; i++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[i]] -= L.A[c] * L.G[i];
				nTaken++;
				if( Verbose ) Console.WriteLine( string.Format( IC, "    twin {0,3} at ({1:0.#}, {2:0.#}, {3:0.#}), peak {4:0.0}/{5:0.0}/{6:0.0}, {7} texels; error {8:0.00}",
					Lights.Count, L.X, L.Y, L.Z, L.A[0] * L.G.Max() * 255, L.A[1] * L.G.Max() * 255, L.A[2] * L.G.Max() * 255, L.Idx.Length, Error() ) );
				if( nTaken % 10 == 0 ) Refit( 4 );
			}
			Refit( 6 );
			return nTaken;
		}

		// (a / (pi (5.7 R)^2) x 255 < 0.5 at the box's edge; at least 1)
		static double _RadiusFor( double a ) { return Math.Max( 1.0, Math.Sqrt( Math.Max( 0, a ) * 255 / (0.5 * Math.PI) ) / 5.7 ); }

		// A directional light's geometry: cos x visible (a ray far back along it), at the given samples...
		void _DirGeometry( double dx, double dy, double dz, IList<int> Cand, out int[] Idx, out double[] G ) {
			double[] g = new double[Cand.Count];
			Parallel.For( 0, Cand.Count, k => {
				LmSample s = S.Samples[Cand[k]];
				double c = -(dx * s.NX + dy * s.NY + dz * s.NZ);
				if( c <= 0 ) return;
				double tr = S.Through( s, -dx * 1e8, -dy * 1e8, -dz * 1e8, 0.5 / 1e8, 1.0 );
				if( tr <= 0 ) return;
				g[k] = c * tr;
			} );
			int n = g.Count( v => v > 0 );
			Idx = new int[n]; G = new double[n];
			int j = 0;
			for( int k = 0; k < Cand.Count; k++ ) if( g[k] > 0 ) { Idx[j] = Cand[k]; G[j] = g[k]; j++; }
		}

		// A sun: directions over the sphere tried on a subsample, the best refined, its geometry over every texel...
		public LmFitLight FindSun() {
			Random Rnd = new Random( 7 );
			List<int> Sub = Enumerable.Range( 0, N ).Where( i => Rnd.Next( Math.Max( 1, N / 20000 ) ) == 0 ).ToList();
			Func<double[], double[]> Dir = a => { double ct = Math.Cos( a[0] ), st = Math.Sin( a[0] ); return new[] { st * Math.Cos( a[1] ), -ct, st * Math.Sin( a[1] ) }; };
			Func<double[], double> Cost = a => {
				double[] d = Dir( a );
				int[] I; double[] G;
				_DirGeometry( d[0], d[1], d[2], Sub, out I, out G );
				return -_Gain( I, G, null, true );
			};
			double[] Best = null; double fBest = 0;
			// (a: angle from straight down, 0-pi; azimuth)
			for( int t = 0; t < 12; t++ ) for( int p = 0; p < 24; p++ ) {
				double[] a = { (t + 0.5) * Math.PI / 12, p * Math.PI / 12 };
				double f = Cost( a );
				if( Best == null || f < fBest ) { Best = a; fBest = f; }
			}
			Best = _NelderMead( Cost, Best, 0.1, 40, ref fBest );
			double[] dd = Dir( Best );
			LmFitLight L = new LmFitLight { Type = 2, X = dd[0], Y = dd[1], Z = dd[2] };
			_DirGeometry( L.X, L.Y, L.Z, Enumerable.Range( 0, N ).ToList(), out L.Idx, out L.G );
			_Gain( L.Idx, L.G, L.A, true );
			return L;
		}

		int _SnapSunsToTwins() {
			int nSnapped = 0;
			List<int> All = Enumerable.Range( 0, N ).ToList();
			foreach( LmFitLight L in Lights.Where( l => l.Type == 2 ).ToList() ) {
				for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] += L.A[c] * L.G[k];
				double fGain = _Gain( L.Idx, L.G, null, true );
				double[] Pick = null; double fPickDeg = 0;
				foreach( double[] d in SunTwins ) {
					double fDot = Math.Max( -1, Math.Min( 1, d[0] * L.X + d[1] * L.Y + d[2] * L.Z ) ), fDeg = Math.Acos( fDot ) * 180 / Math.PI;
					int[] I; double[] G;
					_DirGeometry( d[0], d[1], d[2], All, out I, out G );
					double g = _Gain( I, G, null, true );
					if( fDeg <= SUN_SNAP_DEGREES || g >= SUN_SNAP_SHARE * fGain ) { if( Pick == null || fDeg < fPickDeg ) { Pick = d; fPickDeg = fDeg; } }
				}
				if( Pick != null ) {
					if( Verbose ) Console.WriteLine( string.Format( IC, "    sun ({0:0.####}, {1:0.####}, {2:0.####}) snapped onto the engine's ({3:0.####}, {4:0.####}, {5:0.####}), {6:0.00} degrees",
						L.X, L.Y, L.Z, Pick[0], Pick[1], Pick[2], fPickDeg ) );
					L.X = Pick[0]; L.Y = Pick[1]; L.Z = Pick[2];
					_DirGeometry( L.X, L.Y, L.Z, All, out L.Idx, out L.G );
					nSnapped++;
				}
				_Gain( L.Idx, L.G, L.A, true );
				for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] -= L.A[c] * L.G[k];
			}
			return nSnapped;
		}

		static double[] _NelderMead( Func<double[], double> F, double[] x0, double fStep, int nIter, ref double fBest ) {
			int n = x0.Length;
			double[][] P = new double[n + 1][];
			double[] V = new double[n + 1];
			for( int i = 0; i <= n; i++ ) {
				P[i] = (double[])x0.Clone();
				if( i > 0 ) P[i][i - 1] += fStep;
				V[i] = i == 0 ? fBest : F( P[i] );
			}
			for( int it = 0; it < nIter; it++ ) {
				int[] o = Enumerable.Range( 0, n + 1 ).OrderBy( k => V[k] ).ToArray();
				P = o.Select( k => P[k] ).ToArray(); V = o.Select( k => V[k] ).ToArray();
				double[] c = new double[n];
				for( int i = 0; i < n; i++ ) for( int d = 0; d < n; d++ ) c[d] += P[i][d] / n;
				Func<double, double[]> At = t => c.Select( ( v, d ) => v + t * (P[n][d] - v) ).ToArray();
				double[] r = At( -1 ); double fr = F( r );
				if( fr < V[0] ) {
					double[] e = At( -2 ); double fe = F( e );
					if( fe < fr ) { P[n] = e; V[n] = fe; } else { P[n] = r; V[n] = fr; }
				} else if( fr < V[n - 1] ) {
					P[n] = r; V[n] = fr;
				} else {
					double[] k = At( 0.5 ); double fk = F( k );
					if( fk < V[n] ) { P[n] = k; V[n] = fk; }
					else {
						for( int i = 1; i <= n; i++ ) { P[i] = P[i].Select( ( v, d ) => P[0][d] + 0.5 * (v - P[0][d]) ).ToArray(); V[i] = F( P[i] ); }
					}
				}
			}
			int b = Enumerable.Range( 0, n + 1 ).OrderBy( k => V[k] ).First();
			fBest = V[b];
			return P[b];
		}

		// (FixSuns: the suns' amplitudes stay as they are, e.g. as their shadow edges measure them (lmrefine -sunamp):
		// over a whole world a weak sun and a strong sky fit the smooth light about as well, and we01's refinement faded
		// its sun to a third of what its edges say while the sky stayed at its limit, which turned the thin shadows of
		// its antenna mast into a soft band of sky shadow)
		public bool FixSuns;
		public void SetSun( double[] A ) {
			LmFitLight Sun = Lights.Where( l => l.Type == 2 ).OrderByDescending( l => l.A.Max() ).FirstOrDefault();
			if( Sun == null ) return;
			for( int c = 0; c < 3; c++ ) Sun.A[c] = A[c];
			_Residual();
		}

		// Every amplitude and the sky refitted together: coordinate descent, >= 0, per channel...
		// (-tint t < 1: each lamp's and spot's channel is pulled toward the mean of its other two, k = 2/3 (1/t - 1) as strong
		// as the texels, a = (u + k m) / (1 + k): the coordinate step of least squares plus (1/t - 1) x the spread of its
		// colour about its grey, whose solution keeps t of each channel's distance from the mean, as _PullTint. The
		// channels are swept together for it; free (t = 1) each channel's steps are the same as before)
		public void Refit( int nSweeps ) {
			double fK = Tint < 1 ? 2.0 / 3 * (1 / Math.Max( Tint, 1e-3 ) - 1) : 0;
			double[][] R = new double[3][];
			for( int c = 0; c < 3; c++ ) {
				double[] r = R[c] = new double[N];
				for( int i = 0; i < N; i++ ) r[i] = Obs[c][i] - Known[c][i] - SkyH[c] * SkyA[i] - SkyZ[c] * SkyB[i];
				foreach( LmFitLight L in Lights ) for( int k = 0; k < L.Idx.Length; k++ ) r[L.Idx[k]] -= L.A[c] * L.G[k];
			}
			// (a bound counts while it's broken at the current amplitudes: the active set settles over the sweeps)
			for( int sw = 0; sw < nSweeps; sw++ ) {
				foreach( LmFitLight L in Lights ) {
					if( FixSuns && L.Type == 2 ) continue;
					if( Frozen != null && Frozen.Contains( L ) ) continue;
					if( _OnSurface.Contains( L ) || L.Keep ) continue;
					for( int c = 0; c < 3; c++ ) {
						double[] r = R[c];
						double sgr = 0, sgg = 0;
						for( int k = 0; k < L.Idx.Length; k++ ) { int i = L.Idx[k]; if( !_On( c, i, r[i] ) ) continue; sgr += L.G[k] * (r[i] + L.A[c] * L.G[k]); sgg += L.G[k] * L.G[k]; }
						double a = sgg > 0 ? Math.Max( 0, sgr / sgg ) : 0;
						if( fK > 0 && L.Type != 2 && sgg > 0 ) {
							double m = (L.A[(c + 1) % 3] + L.A[(c + 2) % 3]) / 2;
							a = Math.Max( 0, (sgr / sgg + fK * m) / (1 + fK) );
						}
						// (-satfloor q: no lower than q x the light's other channels' brightest; the brightest itself then
						// raises the others below)
						if( SatFloor > 0 && L.Type != 2 ) a = Math.Max( a, SatFloor * Math.Max( L.A[(c + 1) % 3], L.A[(c + 2) % 3] ) );
						double d = a - L.A[c];
						if( d != 0 ) for( int k = 0; k < L.Idx.Length; k++ ) r[L.Idx[k]] -= d * L.G[k];
						L.A[c] = a;
					}
					if( SatFloor > 0 && L.Type != 2 ) {
						double[] A0 = (double[])L.A.Clone();
						if( _FloorSat( L.A ) ) for( int c = 0; c < 3; c++ ) {
							double d = L.A[c] - A0[c];
							if( d != 0 ) for( int k = 0; k < L.Idx.Length; k++ ) R[c][L.Idx[k]] -= d * L.G[k];
						}
					}
				}
				for( int c = 0; c < 3; c++ ) {
					double[] r = R[c];
					if( _bSkyOn ) {
						for( int t = 0; t < 2; t++ ) {
							double[] B = t == 0 ? SkyA : SkyB;
							double cur = t == 0 ? SkyH[c] : SkyZ[c];
							double sgr = 0, sgg = 0;
							for( int i = 0; i < N; i++ ) { if( B[i] == 0 || !_On( c, i, r[i] ) ) continue; sgr += B[i] * (r[i] + cur * B[i]); sgg += B[i] * B[i]; }
							double a = sgg > 0 ? Math.Max( 0, Math.Min( SkyCap, sgr / sgg ) ) : 0;
							double d = a - cur;
							if( d != 0 ) for( int i = 0; i < N; i++ ) r[i] -= d * B[i];
							if( t == 0 ) SkyH[c] = a; else SkyZ[c] = a;
						}
					}
				}
			}
			if( !NoHotGuard ) foreach( LmFitLight L in Lights ) if( !L.Keep ) _CapHot( L );
			_Residual();
		}

		// lmrefine -ratio d: each fitted light's amplitude corrected by what pasm's bake shows where it shines, not by
		// the model: per channel, A x (sum w retail / sum w rebuilt)^d, w the light's model light at a texel times its
		// share of the fitted lights' light there. A light pasm bakes k times as bright as the model says shows k times
		// too bright in the bake whatever the model thinks, so the ratio needs no model scale (we10's round 2: the
		// model said its refinement would leave 1186, pasm's bake of it 13001; steps sized by the model overshot and
		// the next round swung the other way). Texels both have on the floor, or both saturated, say nothing and are
		// left out; one side clamped still says which way (it only understates how far). A light with fewer than
		// RATIO_MIN_TEXELS texels where it gives at least RATIO_SHARE of the light isn't judged and is left to Refit; a
		// judged one is Frozen (Refit leaves it). Each factor is clamped to [1/RATIO_CLAMP, RATIO_CLAMP]. Returns the
		// judged lights, their factors and texel counts...
		// The sky's colours may pass 1 (-skycap, default 1 as before): the .aid then carries the excess as
		// light_map_skylight_intens (SkySplit). At 1, we01's sky sat at its limit and spots made up the rest...
		public static double SkyCap = 1;
		public HashSet<LmFitLight> Frozen;
		public const int RATIO_MIN_TEXELS = 20;
		public const double RATIO_CLAMP = 3, RATIO_SHARE = 0.25;
		public double RatioMin;
		public List<Tuple<LmFitLight, double[], int>> RatioCorrect( double[][] Rebuilt, bool[] Have, double fDamp ) {
			double[][] Tot = { new double[N], new double[N], new double[N] };
			foreach( LmFitLight L in Lights ) for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Tot[c][L.Idx[k]] += L.A[c] * L.G[k];
			var Judged = new List<Tuple<LmFitLight, double[], int>>();
			Frozen = new HashSet<LmFitLight>();
			foreach( LmFitLight L in Lights ) {
				if( FixSuns && L.Type == 2 ) continue;
				if( L.Keep ) continue;
				double[] f = { 1, 1, 1 };
				int cMain = L.A[0] >= L.A[1] && L.A[0] >= L.A[2] ? 0 : L.A[1] >= L.A[2] ? 1 : 2, nMain = 0;
				for( int c = 0; c < 3; c++ ) {
					if( L.A[c] <= 0 ) continue;
					int q = c == 1 ? 4 : 8, n = 0;
					double so = 0, sb = 0;
					for( int k = 0; k < L.Idx.Length; k++ ) {
						int i = L.Idx[k];
						if( !Have[i] || Tot[c][i] <= 0 ) continue;
						double o = Obs[c][i] * 255, b = Rebuilt[c][i] * 255;
						if( (o <= Floor[c] + q && b <= Floor[c] + q) || (o >= 255 - q && b >= 255 - q) ) continue;
						double l = L.A[c] * L.G[k], s = l / Tot[c][i];
						if( s >= RATIO_SHARE ) n++;
						so += l * s * Obs[c][i]; sb += l * s * Rebuilt[c][i];
					}
					if( c == cMain ) nMain = n;
					if( n < RATIO_MIN_TEXELS || sb <= 0 ) continue;
					f[c] = Math.Max( 1 / RATIO_CLAMP, Math.Min( RATIO_CLAMP, Math.Pow( Math.Max( so, 1e-9 ) / sb, fDamp ) ) );
				}
				if( nMain < RATIO_MIN_TEXELS ) continue;
				// (-ratiomin m: only a light the bake has off by more than m times, either way, is taken from it; the rest stay
				// with Refit. Research 2's round 34: the ratio for every judged light baked 8.87, the model's refit 8.37)...
				if( RatioMin > 1 && f.Max( x => Math.Abs( Math.Log( x ) ) ) < Math.Log( RatioMin ) ) continue;
				// (-tint t < 1: the factors pulled toward their geometric mean, t of each one's log kept, so a lamp's colour
				// changes by at most t of what the bake asks of each channel; its whole colour isn't pulled again each round)
				if( Tint < 1 && L.Type != 2 ) {
					double lm = (Math.Log( f[0] ) + Math.Log( f[1] ) + Math.Log( f[2] )) / 3;
					for( int c = 0; c < 3; c++ ) f[c] = Math.Exp( lm + Tint * (Math.Log( f[c] ) - lm) );
				}
				for( int c = 0; c < 3; c++ ) L.A[c] *= f[c];
				if( SatFloor > 0 && L.Type != 2 ) _FloorSat( L.A );
				Frozen.Add( L );
				Judged.Add( Tuple.Create( L, f, nMain ) );
			}
			if( !NoHotGuard ) foreach( LmFitLight L in Lights ) _CapHot( L );
			_Residual();
			return Judged;
		}

		// A light right against a surface makes the texel pasm's bounce shoots first, and that one shot lights everything
		// near it: we05 round 5's lmfit221, 0.1 units from a wall, made a texel of radiance 95,000 (r + g + b, 1 = full
		// scale) and the bake came out +10 levels brighter on average (LmBake.Bounce at pasm's q 2 says +8.6; direct light
		// alone -0.6). Corrosion's real lights make at most 39, from 7 units away; we05's lights at ~1000 made no flood.
		// So a new light keeps LIGHT_CLEARANCE from every texel, and no light may make a texel hotter than HOT_CAP
		// (its amplitude scaled down to it). lmrefine / lmfit -nohotguard: neither, as before...
		public const double LIGHT_CLEARANCE = 1.0, HOT_CAP = 5000;
		public static bool NoHotGuard;
		// (-clearance f, any lm* command: how far a new light keeps from every texel. Real lights hang in the air: a
		// fitted one a few units off a floor makes a tight pool where retail has a broad one (we01's corridors, 11/15))
		public static double Clearance = LIGHT_CLEARANCE;
		// (lm* -forbid x0 y0 z0 x1 y1 z1: no new light inside that box, e.g. we10's platform core, which retail leaves at its
		// ambient but where the fit kept putting hot lamps, 11/22)...
		public static double[] Forbid;
		// (lm* -allow x0 y0 z0 x1 y1 z1: new lights only inside that box, to look for one area's missing light, e.g. we01's
		// lower floor, 11/24)...
		public static double[] Allow;
		bool _TooClose( double x, double y, double z ) {
			if( Forbid != null && x >= Forbid[0] && x <= Forbid[3] && y >= Forbid[1] && y <= Forbid[4] && z >= Forbid[2] && z <= Forbid[5] ) return true;
			if( Allow != null && !(x >= Allow[0] && x <= Allow[3] && y >= Allow[1] && y <= Allow[4] && z >= Allow[2] && z <= Allow[5]) ) return true;
			return !NoHotGuard && _Near( x, y, z, Clearance ).Count > 0;
		}
		bool _OnTexel( LmFitLight L ) { return L.Type != 2 && !NoHotGuard && _Near( L.X, L.Y, L.Z, LIGHT_CLEARANCE ).Count > 0; }
		bool _TooClose( LmFitLight L ) { return L.Type != 2 && _TooClose( L.X, L.Y, L.Z ); }
		void _CapHot( LmFitLight L ) {
			if( NoHotGuard || L.Type == 2 || L.G == null || L.G.Length == 0 ) return;
			double fPeak = (L.A[0] + L.A[1] + L.A[2]) * L.G.Max();
			if( fPeak <= HOT_CAP ) return;
			for( int c = 0; c < 3; c++ ) L.A[c] *= HOT_CAP / fPeak;
		}

		// Lights until the strongest residual neighbourhood is under fStop (0-1 units) or nMax lights...
		public List<Vec3> Twins = new List<Vec3>();
		public double MinGain = 0.0002, LocalShare = 0.1;

		public void Run( int nMax, double fStop ) {
			HashSet<int> Tried = new HashSet<int>();
			// (the sky only at the end: fitted first it takes up light the lights should)
			// Suns first: given (their colours fitted), else searched, kept while each takes off at least 5% of what's
			// left...
			if( FixedSuns != null ) {
				foreach( double[] d in FixedSuns ) {
					LmFitLight L = new LmFitLight { Type = 2, X = d[0], Y = d[1], Z = d[2] };
					_DirGeometry( L.X, L.Y, L.Z, Enumerable.Range( 0, N ).ToList(), out L.Idx, out L.G );
					_Gain( L.Idx, L.G, L.A, true );
					Lights.Add( L );
					Refit( 6 );
					if( Verbose ) Console.WriteLine( string.Format( IC, "    sun given: direction ({0:0.#####}, {1:0.#####}, {2:0.#####}), colour {3:0.###}/{4:0.###}/{5:0.###}; error {6:0.00}",
						L.X, L.Y, L.Z, L.A[0], L.A[1], L.A[2], Error() ) );
				}
			} else for( int k = 0; k < 3; k++ ) {
				double fBefore = Error();
				LmFitLight L = FindSun();
				if( L.G.Length == 0 || L.A.Max() <= 0 ) break;
				Lights.Add( L );
				Refit( 6 );
				double fAfter = Error();
				if( Verbose ) Console.WriteLine( string.Format( IC, "    sun {0}: direction ({1:0.###}, {2:0.###}, {3:0.###}), colour {4:0.###}/{5:0.###}/{6:0.###}; error {7:0.00} -> {8:0.00}",
					k + 1, L.X, L.Y, L.Z, L.A[0], L.A[1], L.A[2], fBefore, fAfter ) );
				if( fAfter > fBefore * 0.95 ) { Lights.Remove( L ); Refit( 6 ); break; }
			}
			if( FixedSuns == null && SunTwins.Count > 0 && _SnapSunsToTwins() > 0 ) Refit( 6 );
			if( Twins.Count > 0 ) {
				int n = TryAt( Twins, 0.002 );
				if( Verbose ) Console.WriteLine( string.Format( IC, "    {0} of {1} engine light positions taken; error {2:0.00}", n, Twins.Count, Error() ) );
			}
			// Then lights from residual peaks, each taken only when it explains LocalShare of the residual where it
			// reaches (a light's shape: a spurious one, fitting what the model leaves out, indirect light that pasm adds
			// itself, explains little of it) and MinGain of the error left after the suns and twins...
			int nFails = 0;
			double fMinGain = MinGain * Error();
			while( Lights.Count < nMax ) {
				double fSeed;
				LmFitLight L = FindOne( Tried, out fSeed );
				if( L == null || fSeed < fStop ) break;
				_CapHot( L );
				double fGain, fShare = _Share( L, out fGain );
				for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] -= L.A[c] * L.G[k];
				if( L.G.Length == 0 || L.A.Max() * L.G.Max() < fStop * 0.5 || fGain < fMinGain || fShare < LocalShare || _TooClose( L ) ) {
					for( int k = 0; k < L.Idx.Length; k++ ) for( int c = 0; c < 3; c++ ) Res[c][L.Idx[k]] += L.A[c] * L.G[k];
					if( ++nFails > 30 ) break;
					continue;
				}
				nFails = 0;
				Lights.Add( L );
				if( Verbose ) Console.WriteLine( string.Format( IC, "    light {0,3} at ({1:0.#}, {2:0.#}, {3:0.#}), seed {4:0.0}, peak {5:0.0}/{6:0.0}/{7:0.0}, {8} texels; error {9:0.00}",
					Lights.Count, L.X, L.Y, L.Z, fSeed * 255, L.A[0] * L.G.Max() * 255, L.A[1] * L.G.Max() * 255, L.A[2] * L.G.Max() * 255, L.Idx.Length, Error() ) );
				if( Lights.Count % 10 == 0 ) Refit( 6 );
			}
			Refit( 20 );
			// The sky last, kept only if it takes off 2% of the error...
			if( FitSky ) {
				double e0 = Error();
				_bSkyOn = true;
				Refit( 20 );
				if( Error() > e0 * 0.98 ) { SkyH = new double[3]; SkyZ = new double[3]; _bSkyOn = false; Refit( 20 ); }
				_bSkyOn = false;
			}
			// (lights the refit left at nothing are dropped)
			Lights.RemoveAll( l => !l.Keep && (l.G.Length == 0 || l.A.Max() * l.G.Max() * 255 < 0.5) );
		}

		// As bake lights: an omni of the fitted colour, its radius large enough that the cut-off box leaves under
		// half a level, intensity from the amplitude...
		public List<LmLight> AsLights( out List<ApeLight> Ape ) { return ToLights( Lights, out Ape ); }

		public static List<LmLight> ToLights( List<LmFitLight> Fit, out List<ApeLight> Ape ) {
			List<LmLight> L = new List<LmLight>();
			Ape = new List<ApeLight>();
			int n = 0;
			foreach( LmFitLight f in Fit ) {
				double a = f.A.Max();
				if( a <= 0 ) continue;
				ApeLight l = new ApeLight();
				l.Name = string.Format( "lmfit{0:000}", ++n );
				double fI;
				if( f.Type == 2 ) {
					l.Type = 2;
					l.Dir = new Vec3( (float)f.X, (float)f.Y, (float)f.Z );
					fI = a;
				} else if( f.Type == 0 ) {
					// (the amplitude is 2.85 x radius x 20 x intensity)
					double R = f.R > 0 ? f.R : 1;
					if( R > 316 ) R = 300;		// (pasm takes a radius over 316.2 as 500: written under it, the amplitude kept)
					fI = a / (57 * R);
					l.Type = 0;
					l.Sphere.Radius = (float)R;
					l.Sphere.Pos = new Vec3( (float)f.X, (float)f.Y, (float)f.Z );
					l.Dir = new Vec3( (float)f.DX, (float)f.DY, (float)f.DZ );
					l.SpotInner = (float)f.Inner; l.SpotOuter = (float)f.Outer;
				} else {
					// (the radius the geometry was taken over; the amplitude is 2.85 x radius x intensity)
					double R = f.R > 0 ? f.R : _RadiusFor( a );
					if( R > 316 ) R = 300;		// (as for spots: pasm's radius 500 above 316.2)
					fI = a / (2.85 * R);
					l.Type = 1;
					l.Sphere.Radius = (float)R;
					l.Sphere.Pos = new Vec3( (float)f.X, (float)f.Y, (float)f.Z );
				}
				l.Color = new Vec3( (float)(f.A[0] / a), (float)(f.A[1] / a), (float)(f.A[2] / a) );
				l.Intensity = (float)fI;
				l.Flags = 0x30;
				l.Orientation.Right = new Vec3( 1, 0, 0 ); l.Orientation.Up = new Vec3( 0, 1, 0 ); l.Orientation.Front = new Vec3( 0, 0, 1 ); l.Orientation.Pos = l.Sphere.Pos;
				if( l.Type != 1 ) LightsFile.Orient( l );
				l.CoronaTex = ""; l.PerPixelTex = ""; l.ParentBone = "";
				Ape.Add( l );
				L.Add( LmLight.FromApe( l ) );
			}
			return L;
		}
	}

	static class LightFitCmd {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		// The occluders a recovery found not to block (<world>_recover.txt's "not blocking: <group name> (...)" lines;
		// the names as LmScene gives them, so the same here)...
		public static HashSet<int> ClearOff( LmScene S, string sFile ) {
			HashSet<int> Off = new HashSet<int>();
			foreach( string sLine in File.ReadAllLines( sFile ) ) {
				if( !sLine.StartsWith( "not blocking: " ) ) continue;
				string sName = sLine.Substring( 14 );
				int nParen = sName.IndexOf( " (" );
				if( nParen >= 0 ) sName = sName.Substring( 0, nParen );
				int g = S.GroupNames.IndexOf( sName );
				if( g >= 0 ) Off.Add( g ); else Console.WriteLine( "  -clear: no occluder " + sName );
			}
			return Off;
		}

		// The engine's directional lights (not bake lights) of a compiled world: their directions, as the decompiler
		// gives them (APE type 2; the compiled numbering differs)...
		public static List<double[]> SunTwins( XbWorld w ) {
			return w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) == 0 ).Select( x => Decompile.Light( x, "" ) )
				.Where( l => l.Type == 2 ).Select( l => { double n = Math.Sqrt( l.Dir.X * l.Dir.X + l.Dir.Y * l.Dir.Y + l.Dir.Z * l.Dir.Z ); return new[] { l.Dir.X / n, l.Dir.Y / n, l.Dir.Z / n }; } )
				.Where( d => !double.IsNaN( d[0] ) ).ToList();
		}

		// The model's texels for a light set against retail: RMS per channel...
		static double[] _Score( LmScene S, List<LmLight> Lights, double[] SkyH, double[] SkyZ, int[] Floor ) {
			double[] Sq = new double[3];
			object Lock = new object();
			Lights = LmLight.Dedup( Lights );
			Parallel.For( 0, S.Samples.Count, () => new double[3], ( k, st, acc ) => {
				LmSample s = S.Samples[k];
				double[] rgb = new double[3];
				foreach( LmLight L in Lights ) S.Direct( s, L, rgb, true );
				if( SkyH != null ) S.Sky( s, SkyH, SkyZ, 1.0, rgb, true );
				int[] t = LmScene.BaseTexel( rgb, Floor );
				int[] o = { s.R, s.G, s.B };
				for( int c = 0; c < 3; c++ ) { double d = t[c] - o[c]; acc[c] += d * d; }
				return acc;
			}, acc => { lock( Lock ) for( int c = 0; c < 3; c++ ) Sq[c] += acc[c]; } );
			return Sq.Select( v => Math.Sqrt( v / S.Samples.Count ) ).ToArray();
		}

		// lmfit <mst> <world> [-ref <source .wld>] [-samples n] [-max n] [-stop levels] [-nosky] [-v] [-out <lights .txt>]
		//   [-suns <lights .txt>] [-clear <world>_recover.txt] [-nospots]
		// -suns: the suns of a lights file (directions as they are, e.g. from sun_search.sh), no sun search.
		// -clear: the occluders a recovery (worlds --recover) found not to block, out of the shadows here too.
		// -max 0: suns, twins and sky only (what sun_search.sh starts from).
		public static int Run( string[] asArgs ) {
			string sWorld = asArgs[2];
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 300000;
			int nMax = Opt( "-max" ) != null ? int.Parse( Opt( "-max" ) ) : 400;
			double fStop = (Opt( "-stop" ) != null ? double.Parse( Opt( "-stop" ), IC ) : 4.0) / 255;
			string sRef = Opt( "-ref" ), sOut = Opt( "-out" );
			using( Mst Master = new Mst( asArgs[1] ) ) {
				MstEntry e = Master.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, sWorld, StringComparison.OrdinalIgnoreCase ) );
				XbWorld w = XbWorld.Read( Master.Read( e ) );
				// Casters: static placements (inst flag 0x8)...
				var Objects = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				DateTime t0 = DateTime.Now;
				LmScene S = LmScene.Build( Master, w, Objects, nSamples );
				List<LmLight> Kept = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) != 0 ).Select( x => LmLight.FromApe( Decompile.Light( x, "" ) ) ).Where( l => l.Type != 3 ).ToList();
				Console.WriteLine( "{0}: {1} samples, {2} casters ({3} static objects), {4} kept bake lights, {5:0.0} s", sWorld, S.Samples.Count, S.Casters, S.CasterObjects, Kept.Count, (DateTime.Now - t0).TotalSeconds );
				if( Opt( "-clear" ) != null ) {
					S.Bvh.Off = ClearOff( S, Opt( "-clear" ) );
					Console.WriteLine( "  {0} occluders not blocking", S.Bvh.Off.Count );
				}
				LightFitter F = new LightFitter( S, Kept );
				if( Opt( "-suns" ) != null ) {
					int[] fl; double[] sh, sz;
					F.FixedSuns = LightRefine.Read( Opt( "-suns" ), out fl, out sh, out sz ).Where( l => l.Type == 2 ).Select( l => new[] { l.X, l.Y, l.Z } ).ToList();
					Console.WriteLine( "  {0} suns given", F.FixedSuns.Count );
				}
				F.Verbose = asArgs.Contains( "-v" );
				// (the engine lights' positions, omnis and spots, as candidates)
				if( !asArgs.Contains( "-notwins" ) ) {
					F.Twins = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) == 0 && (x.Type == 1 || x.Type == 2) ).Select( x => x.Influence.Pos ).ToList();
					F.SunTwins = SunTwins( w );
				}
				F.FitSky = !asArgs.Contains( "-nosky" );
				F.FitSpots = !asArgs.Contains( "-nospots" );
				LightFitter.NoHotGuard = asArgs.Contains( "-nohotguard" );
				if( Opt( "-mingain" ) != null ) F.MinGain = double.Parse( Opt( "-mingain" ), IC );
				if( Opt( "-localshare" ) != null ) F.LocalShare = double.Parse( Opt( "-localshare" ), IC );
				Console.WriteLine( "  floor {0}/{1}/{2}; error before {3:0.00}{4}", F.Floor[0], F.Floor[1], F.Floor[2], F.Error(), F.Overlit > 0 ? string.Format( "; {0} texel channels left out, the kept lights alone far past them", F.Overlit ) : "" );
				t0 = DateTime.Now;
				F.Run( nMax, fStop );
				List<ApeLight> Ape;
				List<LmLight> Fit = F.AsLights( out Ape );
				Console.WriteLine( string.Format( IC, "  {0} lights fitted in {1:0.0} s; sky h {2:0.00}/{3:0.00}/{4:0.00} z {5:0.00}/{6:0.00}/{7:0.00}; error after {8:0.00}",
					Fit.Count, (DateTime.Now - t0).TotalSeconds, F.SkyH[0], F.SkyH[1], F.SkyH[2], F.SkyZ[0], F.SkyZ[1], F.SkyZ[2], F.Error() ) );
				bool bSky = F.SkyH.Concat( F.SkyZ ).Max() > 0.004;
				double[] Rms = _Score( S, Kept.Concat( Fit ).ToList(), bSky ? F.SkyH : null, F.SkyZ, F.Floor );
				Console.WriteLine( string.Format( IC, "  fitted: RMS {0:0.0}/{1:0.0}/{2:0.0}", Rms[0], Rms[1], Rms[2] ) );
				if( sRef != null ) {
					ApeFile f = ApeFile.Read( File.ReadAllBytes( sRef ) );
					List<LmLight> True = f.Lights.Where( l => (l.Flags & 0x20) != 0 && (l.Flags & 0x2) == 0 && l.Type != 3 ).Select( LmLight.FromApe ).ToList();
					int[] TFloor = LmLight.AmbientFloor( f.Lights );
					var Sky = LightModelCmd.ReadSky( Path.ChangeExtension( sRef, ".aid" ) );
					double[] TR = _Score( S, True, Sky != null ? Sky.Item1 : null, Sky != null ? Sky.Item2 : null, TFloor );
					var Stripped = f.Lights.Where( l => (l.Flags & 0x10) != 0 && l.Type != 3 ).ToList();
					Console.WriteLine( string.Format( IC, "  source's lights: RMS {0:0.0}/{1:0.0}/{2:0.0}; floor {3}/{4}/{5}; {6} bake lights ({7} lightmap-only)", TR[0], TR[1], TR[2], TFloor[0], TFloor[1], TFloor[2], True.Count, Stripped.Count ) );
					// Fitted lights against the stripped ones: distance to the nearest, both ways...
					Func<double, double, double, IEnumerable<ApeLight>, double> Nearest = ( x, y, z, L ) => L.Select( l => Math.Sqrt( (l.Sphere.Pos.X - x) * (l.Sphere.Pos.X - x) + (l.Sphere.Pos.Y - y) * (l.Sphere.Pos.Y - y) + (l.Sphere.Pos.Z - z) * (l.Sphere.Pos.Z - z) ) ).DefaultIfEmpty( 1e9 ).Min();
					double[] dFit = Ape.Select( l => Nearest( l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z, Stripped ) ).OrderBy( v => v ).ToArray();
					double[] dTrue = Stripped.Select( l => Nearest( l.Sphere.Pos.X, l.Sphere.Pos.Y, l.Sphere.Pos.Z, Ape ) ).OrderBy( v => v ).ToArray();
					Func<double[], string> Q = a => a.Length == 0 ? "-" : string.Format( IC, "median {0:0.#}, within 10: {1}/{2}", a[a.Length / 2], a.Count( v => v <= 10 ), a.Length );
					Console.WriteLine( "  fitted -> nearest stripped: " + Q( dFit ) + "; stripped -> nearest fitted: " + Q( dTrue ) );
				}
				if( sOut != null ) {
					using( StreamWriter W = new StreamWriter( sOut ) ) {
						W.WriteLine( string.Format( IC, "# {0}: floor {1}/{2}/{3}; sky h {4:0.###}/{5:0.###}/{6:0.###} z {7:0.###}/{8:0.###}/{9:0.###}", sWorld, F.Floor[0], F.Floor[1], F.Floor[2], F.SkyH[0], F.SkyH[1], F.SkyH[2], F.SkyZ[0], F.SkyZ[1], F.SkyZ[2] ) );
						foreach( ApeLight l in Ape ) W.WriteLine( LightsFile.Line( l ) );
					}
				}
			}
			return 0;
		}
	}
}

namespace Unpasm {

	// lmapply <source .wld> <lmfit -out file> <out .wld> [<source .aid> <out .aid>]: the source with its lightmap-only
	// lights (and lightmap ambient) replaced by the fitted ones, an ambient *onlylm light for the fitted floor, and
	// the fitted sky written into the .aid...
	static class LmApply {
		static readonly System.Globalization.CultureInfo IC = System.Globalization.CultureInfo.InvariantCulture;

		public static int Run( string[] asArgs ) {
			ApeFile f = ApeFile.Read( System.IO.File.ReadAllBytes( asArgs[1] ) );
			int nBefore = f.Lights.Count;
			f.Lights.RemoveAll( l => (l.Flags & 0x10) != 0 || (l.Type == 3 && (l.Flags & 0x20) != 0) );
			int nStripped = nBefore - f.Lights.Count;
			int[] Floor;
			double[] SkyH, SkyZ;
			List<ApeLight> Fitted = LightsFile.ParseLights( asArgs[2], out Floor, out SkyH, out SkyZ );
			f.Lights.AddRange( Fitted );
			int nAdded = Fitted.Count;
			// (pasm floors every texel at colour x 0.5 x intensity; the floor read back is quantized to 5/6/5 bits, so
			// half a step more keeps the same stored value)
			if( Floor.Max() > 0 ) {
				ApeLight Amb = LightsFile.New( "lmambient", 3 );
				int[] q = { 4, 2, 4 };
				Amb.Color = new Vec3( Math.Min( 1f, (Floor[0] + (Floor[0] > 0 ? q[0] : 0)) * 2f / 255 ), Math.Min( 1f, (Floor[1] + (Floor[1] > 0 ? q[1] : 0)) * 2f / 255 ), Math.Min( 1f, (Floor[2] + (Floor[2] > 0 ? q[2] : 0)) * 2f / 255 ) );
				Amb.Intensity = 1;
				f.Lights.Add( Amb );
			}
			System.IO.File.WriteAllBytes( asArgs[3], f.Write() );
			Console.WriteLine( "{0}: {1} lightmap-only lights out, {2} fitted in{3}; floor {4}/{5}/{6}", System.IO.Path.GetFileName( asArgs[3] ), nStripped, nAdded, Floor.Max() > 0 ? " + ambient" : "", Floor[0], Floor[1], Floor[2] );
			if( asArgs.Length > 5 ) {
				var Lines = System.IO.File.ReadAllLines( asArgs[4] ).Where( s => !s.TrimStart().StartsWith( "light_map_skylight" ) ).ToList();
				if( SkyH != null ) {
					Lines.Add( "# Sky light fitted to retail's lightmaps by unpasm lmfit:" );
					Lines.Add( "light_map_skylight_detail=" + LmScene.SkyDetail );
					string[] k = { "red", "green", "blue" };
					int[] H, Z;
					double fIntens = LmRecovery.SkySplit( SkyH, SkyZ, out H, out Z );
					for( int c = 0; c < 3; c++ ) Lines.Add( string.Format( IC, "light_map_skylight_horiz_{0}={1}", k[c], H[c] ) );
					for( int c = 0; c < 3; c++ ) Lines.Add( string.Format( IC, "light_map_skylight_zenith_{0}={1}", k[c], Z[c] ) );
					Lines.Add( string.Format( IC, "light_map_skylight_intens={0:0.###}", fIntens ) );
				}
				System.IO.File.WriteAllLines( asArgs[5], Lines );
				Console.WriteLine( "{0}: sky {1}", System.IO.Path.GetFileName( asArgs[5] ), SkyH != null ? "fitted" : "none" );
			}
			return 0;
		}

	}
}

namespace Unpasm {

	// What a compiled world's bake lost, read back from its lightmaps (worlds --recover): the fitter's half (Run, Store); the
	// data-file reader and the fields are in core\Recovery.cs...
	partial class LmRecovery {
		// An occluder is taken as not blocking when the texels it alone shades fit at least this much better clear,
		// over at least this many texels...
		public const double CLEAR_SHARE = 0.6;
		public const int CLEAR_TEXELS = 8;

		public static int MaxLights = 150;
		public static LmRecovery Run( Mst Master, XbWorld w, int nSamples ) {
			LmRecovery R = new LmRecovery();
			List<int> ShapeIdx = Enumerable.Range( 0, w.Shapes.Count ).Where( i => w.Shapes[i].Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( w.Shapes[i].MeshName ) && (w.Shapes[i].MeshInstFlags & 0x8) != 0 ).ToList();
			LmScene S = LmScene.Build( Master, w, ShapeIdx.Select( i => Tuple.Create( LmScene.CasterName( w.Shapes[i] ), w.Shapes[i].Mtx ) ), nSamples );
			if( S.Samples.Count == 0 ) { R.Report.Add( "no lightmap texels" ); return R; }
			List<LmLight> Kept = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) != 0 ).Select( x => LmLight.FromApe( Decompile.Light( x, "" ) ) ).Where( l => l.Type != 3 ).ToList();
			List<Vec3> Twins = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) == 0 && (x.Type == 1 || x.Type == 2) ).Select( x => x.Influence.Pos ).ToList();
			Func<LightFitter> Fit = () => {
				LightFitter Fx = new LightFitter( S, Kept );
				Fx.Twins = Twins;
				Fx.SunTwins = LightFitCmd.SunTwins( w );
				Fx.Run( MaxLights, 4.0 / 255 );
				return Fx;
			};
			// Pass 1: lights with every occluder blocking; then the occluders the lightmaps say didn't...
			LightFitter F1 = Fit();
			List<ApeLight> Ape1;
			List<LmLight> L1 = F1.AsLights( out Ape1 );
			bool bSky1 = F1.SkyH.Concat( F1.SkyZ ).Max() > 0.004;
			var Scores = LightBlock.Score( S, Kept.Concat( L1 ).ToList(), bSky1 ? F1.SkyH : null, F1.SkyZ, F1.Floor );
			HashSet<int> Off = new HashSet<int>();
			foreach( LmBlockScore B in Scores.Values ) {
				if( B.Texels < CLEAR_TEXELS || B.Blocking <= 0 || B.Gain / B.Blocking < CLEAR_SHARE ) continue;
				var gw = S.GroupWorld[B.Group];
				if( gw.Item1 >= 0 ) {
					XbMaterial x = w.Meshes[gw.Item1].Materials[gw.Item2];
					R.MtlFlags[x] = Decompile.MAT_DO_NOT_BLOCK_LM;
					Off.Add( B.Group );
				} else {
					// (an object with baked lighting of its own was in the bake: pasm's *nolmblock does nothing for objects,
					// and *nolmuse would lose its colours; those stay)
					XbShapeInit p = w.Shapes[ShapeIdx[gw.Item2]];
					if( p.ColorStreams.Count > 0 || p.LightMaps.Any( l => !string.IsNullOrEmpty( l ) ) ) continue;
					R.NoLMUse.Add( ShapeIdx[gw.Item2] );
					Off.Add( B.Group );
				}
				R.Report.Add( string.Format( IC, "not blocking: {0} ({1} texels, {2:0.0} levels of light each, fits {3:0%} better clear)", S.GroupNames[B.Group], B.Texels, B.Light / B.Texels, B.Gain / B.Blocking ) );
			}
			// Pass 2: the lights again with those taken out of the shadows...
			S.Bvh.Off = Off;
			LightFitter F = Off.Count > 0 ? Fit() : F1;
			List<ApeLight> Ape;
			F.AsLights( out Ape );
			R.Lights = Ape;
			R.Floor = F.Floor;
			if( F.SkyH.Concat( F.SkyZ ).Max() > 0.004 ) { R.SkyH = F.SkyH; R.SkyZ = F.SkyZ; }
			// (the floor as an ambient *onlylm light, half a 5/6/5 step up so it stores the same)
			if( R.Floor.Max() > 0 ) {
				int[] q = { 4, 2, 4 };
				ApeLight Amb = new ApeLight();
				Amb.Name = "lmambient"; Amb.Type = 3; Amb.Flags = 0x30; Amb.Intensity = 1; Amb.LightID = 0xffff;
				Amb.CoronaTex = Amb.PerPixelTex = Amb.ParentBone = ""; Amb.CoronaScale = 1;
				Amb.Orientation.Right = new Vec3( 1, 0, 0 ); Amb.Orientation.Up = new Vec3( 0, 1, 0 ); Amb.Orientation.Front = new Vec3( 0, 0, 1 );
				Amb.Color = new Vec3( Math.Min( 1f, (R.Floor[0] + (R.Floor[0] > 0 ? q[0] : 0)) * 2f / 255 ), Math.Min( 1f, (R.Floor[1] + (R.Floor[1] > 0 ? q[1] : 0)) * 2f / 255 ), Math.Min( 1f, (R.Floor[2] + (R.Floor[2] > 0 ? q[2] : 0)) * 2f / 255 ) );
				R.Lights.Add( Amb );
			}
			R.Report.Insert( 0, string.Format( IC, "{0} lightmap-only lights fitted ({1} suns), floor {2}/{3}/{4}, sky {5}; {6} world materials *nolmblock, {7} objects *nolmuse",
				Ape.Count, Ape.Count( l => l.Type == 2 ), R.Floor[0], R.Floor[1], R.Floor[2], R.SkyH != null ? string.Format( IC, "h {0:0.##}/{1:0.##}/{2:0.##} z {3:0.##}/{4:0.##}/{5:0.##}", R.SkyH[0], R.SkyH[1], R.SkyH[2], R.SkyZ[0], R.SkyZ[1], R.SkyZ[2] ) : "none",
				R.MtlFlags.Count, R.NoLMUse.Count ) );
			return R;
		}

		// lmstore <mst> <world> <lights file> [<world>_recover.txt] [-note <text>] [-out <folder>]: a world's lights and
		// non-blocking occluders as its stored answer (see FromStore)...
		public static int Store( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			string sOut = Opt( "-out" ) ?? DataFiles.Worlds;
			Directory.CreateDirectory( sOut );
			string sRecover = asArgs.Length > 4 && !asArgs[4].StartsWith( "-" ) ? asArgs[4] : null;
			using( Mst M = new Mst( asArgs[1] ) ) {
				MstEntry e = M.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) );
				List<string> L = new List<string>();
				List<string> Lights = File.ReadAllLines( asArgs[3] ).Where( s => s.Trim().Length > 0 ).ToList();
				L.Add( Lights.FirstOrDefault( s => s.StartsWith( "# " ) ) ?? "# " + e.Base + ": floor 0/0/0; sky h 0/0/0 z 0/0/0" );
				L.Add( "#! sha256 " + Hash( M.Read( e ) ) );
				L.Add( "#! from " + (Opt( "-note" ) ?? Path.GetFileName( asArgs[3] )) );
				if( sRecover != null ) foreach( string s in File.ReadAllLines( sRecover ).Where( x => x.StartsWith( "not blocking: " ) ) ) {
					string sName = s.Substring( 14 );
					int n = sName.IndexOf( " (" );
					L.Add( "#! clear " + (n >= 0 ? sName.Substring( 0, n ) : sName) );
				}
				L.AddRange( Lights.Where( s => !s.StartsWith( "#" ) ) );
				string sFile = Path.Combine( sOut, e.Base.ToLowerInvariant() + ".txt" );
				File.WriteAllLines( sFile, L );
				Console.WriteLine( "{0}: {1} lights, {2} occluders not blocking", sFile, L.Count( s => !s.StartsWith( "#" ) ), L.Count( s => s.StartsWith( "#! clear " ) ) );
			}
			return 0;
		}
	}
}
