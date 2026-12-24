//////////////////////////////////////////////////////////////////////////////////////
// LightBake.cs - pasm's lightmap bake inside unpasm, at the texels LmScene samples: the
//   direct light (LmScene.Direct, Sky), then pasm's indirect light, then the texel.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm's indirect light (pasm2\LightMapping\Radiosity.cpp, DispenseLight / EmitHighestEnergy)
// at internal quality q = light_map_detail - 1 (retail's and our .aids' 3: q = 2):
// _anIterations[q] times (q = 2: 10), the element with the most radiance (r + g + b) shoots
// it, times its material's tint (TintRGB, white unless *tint), at every element it sees
// within 10000 units on each axis:
//   F = cos(shooter) x cos(receiver) x visible / (pi r^2) x _fMul[q] (q = 2: 1), clamped
//   to 0-1, reflectance 1; the receiver's illumination and radiance both take F x the
//   shooter's radiance, and the shooter's radiance is spent. (This was first run at q = 3,
//   50 shots x 50, which floods: the reason it looked "worse with the bounce".) At q = 2 it
//   reproduces pasm's floods: we05's round-5 lights bake +10.6/+10.1/+7.5 brighter than
//   retail on average in pasm, +8.6/+8.5/+5.8 here (direct only: -0.6); round 4's +0.4 /
//   -0.6. A light right against a surface makes a texel hot enough that one shot lights
//   everything near it.
// Radiance starts as the direct light (lights and sky), illumination as 0.01 + the direct
// light (LmScene.BASE). A light equal to an earlier one is dropped as pasm's FindLight does
// (LmLight.Dedup). pasm's elements are its own lightmap texels; here they are retail's (LmScene's
// samples), which match pasm's when the lumel size does. Left out: BlendEdges and
// FixUpLightValues (edge texels), area lights, emissive surfaces.
//
// lmbake <retail mst> <world> <lights file> [-rebuilt <mst> <copy>] [-source <wld>] [-bounce [-shots n]
//   [-mul f]] [-samples n] [-dump <csv>] [-why x y z] [-masks] [-nomasks] [-noedgerule] [-keepadd] [-castnodraw] [-maskbottomleft]
//   [-masktint] [-compiledcasters] [-keepdups] [-masterorder] [-masteredges] [-orderdump <file>]
// Measured (11/13, the lights pasm baked in the snapshot): this bake against pasm's own, mean RMS of R/G/B:
// Corrosion's real lights 12.6 (ordinary texels where pasm agrees with retail 3.2; tiny triangles, which
// pasm fills from neighbouring texels, 28), Journey 6.6 (2.7), Night Sneak 1 4.4 (1.7), we03 3.0 (2.7).
// It needs pasm's ray rules (LmBvh.Transmit): edge neighbours of the receiver's triangle never block, a
// transparency mask passes 1 - its corner texel's alpha, world ADD_BASE / ADD_vBASE materials don't cast.
//
// lmloop <retail mst> <world> <lights in> <lights out> [-rounds n] [-new n] [-damping f] [-nosky]
//   [-nospots] [-clear <world>_recover.txt] [-source <wld>] [-samples n] [-v]
// refine_rounds.sh without pasm: each round this bake of the lights, scored against retail (RMS over the
// texels), the best kept; from the best, lmrefine's step (LightFitter.InitRefine / Refine) against this
// bake; a round worse than the best goes back to the best's lights with half the damping and new lights.
// The best lights go to <lights out> after every round.
// Bakes the lights file (lmfit's format; the world's kept bake lights added) and prints its
// RMS against retail, and with -rebuilt against pasm's bake of the same lights (each texel
// found in the rebuild by its triangle, as lmcompare does).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 3DS port    Created.
// 12/03/26 3DS port    Duplicate lights dropped; -masktint, -compiledcasters, -keepdups (the old rules).
// 12/11/26 lmtools     Lights files read and written by core\Recovery.cs (LightsFile), shared with unpasm.
// 12/20/26 lmtools     -dump: the sample's index (k), to join a dump with -ldump rows.
// 12/24/26 lmtools     -source with PASMRASTER=1 also gives pasm's triangle order (texel owners, edge links); -masterorder,
//                      -masteredges, -orderdump.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Unpasm {

	static class LmBake {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		public const int SHOTS = 1;			// _anIterations[1]: light_map_detail 2, the level retail baked every world at (10 until 11/26, for detail 3)
		public const double MUL = 1;			// _fMul[2]
		public static bool ShowShots;			// (lmbake -shooters: each shot's texel and radiance)

		// The direct light (lights and sky) at every sample, 0-1 units, before clamping...
		public static double[][] Direct( LmScene S, List<LmLight> Lights, double[] SkyH, double[] SkyZ, double fSkyIntens ) {
			int N = S.Samples.Count;
			Lights = LmLight.Dedup( Lights );
			double[][] Illum = new double[N][];
			Parallel.For( 0, N, k => {
				double[] rgb = new double[3];
				foreach( LmLight L in Lights ) S.Direct( S.Samples[k], L, rgb, true );
				if( SkyH != null ) S.Sky( S.Samples[k], SkyH, SkyZ, fSkyIntens, rgb, true );
				Illum[k] = rgb;
			} );
			return Illum;
		}

		// pasm's indirect light, added to Illum (see the header); returns the shots taken. As pasm, it stops when the
		// brightest radiance (r + g + b) is under 0.01 (m_fThreshold), or over twice what the first shot's was ("Light in
		// scene has increased! Aborting."): a hot texel's first shot floods its neighbours (F is 1 within ~4 units), and
		// the second brightest is then over twice the first, so pasm's bounce is often one shot...
		public static int Bounce( LmScene S, double[][] Illum, int nShots, double fMul ) {
			int N = S.Samples.Count;
			double[][] Rad = new double[N][];
			for( int i = 0; i < N; i++ ) Rad[i] = (double[])Illum[i].Clone();
			int nShot = 0;
			double fMax = 0;
			for( ; nShot < nShots; nShot++ ) {
				int iB = -1; double fB = 0;
				for( int i = 0; i < N; i++ ) { double f = Rad[i][0] + Rad[i][1] + Rad[i][2]; if( f > fB ) { fB = f; iB = i; } }
				if( iB < 0 || fB <= 0.01 ) break;
				if( nShot == 0 ) fMax = fB * 2;
				else if( fB > fMax ) break;
				if( Rad[iB][0] < 0.01 && Rad[iB][1] < 0.01 && Rad[iB][2] < 0.01 ) break;
				LmSample Sh = S.Samples[iB];
				double[] E0 = (double[])Rad[iB].Clone();
				if( ShowShots ) Console.WriteLine( string.Format( IC, "    shot {0}: texel at ({1:0.##}, {2:0.##}, {3:0.##}) normal ({4:0.##}, {5:0.##}, {6:0.##}), radiance {7:0.###}/{8:0.###}/{9:0.###}",
					nShot + 1, Sh.X, Sh.Y, Sh.Z, Sh.NX, Sh.NY, Sh.NZ, E0[0], E0[1], E0[2] ) );
				Parallel.For( 0, N, j => {
					if( j == iB ) return;
					LmSample s = S.Samples[j];
					double vx = Sh.X - s.X, vy = Sh.Y - s.Y, vz = Sh.Z - s.Z;
					if( Math.Abs( vx ) >= 10000 || Math.Abs( vy ) >= 10000 || Math.Abs( vz ) >= 10000 ) return;
					double r2 = vx * vx + vy * vy + vz * vz;
					if( r2 <= 0 ) return;
					double r = Math.Sqrt( r2 ), ux = vx / r, uy = vy / r, uz = vz / r;
					// (as pasm: the product of the two cosines, then clamped, so two surfaces back to back count too)
					double F = -(ux * Sh.NX + uy * Sh.NY + uz * Sh.NZ) * (ux * s.NX + uy * s.NY + uz * s.NZ) / (Math.PI * r2) * fMul;
					if( F <= 0 ) return;
					if( F > 1 ) F = 1;
					// (pasm's EmitHighestEnergy traces from the shooter to the receiver with the shooter's triangle as the
					// origin (m_pOrigTri = m_BrightestElem->pTri): its edge links, its plane for the coplanar and 0.1 rules,
					// u from 0.001 to 0.99 (_bIndirect))...
					double tr = S.Bvh.Transmit( Sh.X, Sh.Y, Sh.Z, -vx, -vy, -vz, 0.001, 0.99, Sh.Plane, S.TriOf( Sh ) );
					if( tr <= 0 ) return;
					F *= tr;
					double[] I = Illum[j], R = Rad[j];
					for( int c = 0; c < 3; c++ ) { double e = F * E0[c]; I[c] += e; R[c] += e; }
				} );
				for( int c = 0; c < 3; c++ ) Rad[iB][c] = Math.Max( 0, Rad[iB][c] - E0[c] );
			}
			return nShot;
		}

		// The whole bake: direct, indirect, then texels (0-255): pasm's 0.01 start, its 3x3 filter or not, the floor...
		public static int[][] Bake( LmScene S, List<LmLight> Lights, double[] SkyH, double[] SkyZ, double fSkyIntens, int[] Floor, int nShots, double fMul, bool bFilter ) {
			double[][] Direct0 = Direct( S, Lights, SkyH, SkyZ, fSkyIntens );
			double[][] Illum = Direct0.Select( a => (double[])a.Clone() ).ToArray();
			if( nShots > 0 ) Bounce( S, Illum, nShots, fMul );
			return Texels( S, Direct0, Illum, Lights, SkyH, SkyZ, fSkyIntens, Floor, bFilter );
		}

		// Texels from the direct light and the full illumination (direct + indirect) at the samples. pasm's last step
		// (LightMapTex.cpp, light_map_subsample 0): every texel the average of the 3x3 around it, on the 8-bit values
		// (clamped, truncated), then the floor (ApplyMinRGB). The neighbours are the sample's triangle a texel along
		// the lightmap's u and v, clamped onto it (pasm's GrowData fills past a chart's edge from the texels inside);
		// their direct light is computed, their indirect taken as the centre's (it changes slowly)...
		public static int[][] Texels( LmScene S, double[][] Direct0, double[][] Illum, List<LmLight> Lights, double[] SkyH, double[] SkyZ, double fSkyIntens, int[] Floor, bool bFilter ) {
			int N = S.Samples.Count;
			Lights = LmLight.Dedup( Lights );
			int[][] T = new int[N][];
			Parallel.For( 0, N, k => {
				LmSample s0 = S.Samples[k];
				double[] Ind = { Illum[k][0] - Direct0[k][0] + LmScene.BASE, Illum[k][1] - Direct0[k][1] + LmScene.BASE, Illum[k][2] - Direct0[k][2] + LmScene.BASE };
				if( !bFilter || s0.TriIdx < 0 ) {
					T[k] = LmScene.Texel( new[] { Direct0[k][0] + Ind[0], Direct0[k][1] + Ind[1], Direct0[k][2] + Ind[2] }, Floor );
					return;
				}
				double[] D = S.TriData[s0.TriIdx];
				int[] Sum = new int[3];
				for( int j = -1; j <= 1; j++ ) for( int i = -1; i <= 1; i++ ) {
					double[] rgb;
					if( i == 0 && j == 0 ) rgb = Direct0[k];
					else {
						double w0 = Math.Max( 0, s0.W[0] + i * D[18] + j * D[21] ), w1 = Math.Max( 0, s0.W[1] + i * D[19] + j * D[22] ), w2 = Math.Max( 0, s0.W[2] + i * D[20] + j * D[23] );
						double ws = w0 + w1 + w2;
						if( ws <= 0 ) { rgb = Direct0[k]; }
						else {
							w0 /= ws; w1 /= ws; w2 /= ws;
							LmSample p = new LmSample();
							p.X = w0 * D[0] + w1 * D[3] + w2 * D[6]; p.Y = w0 * D[1] + w1 * D[4] + w2 * D[7]; p.Z = w0 * D[2] + w1 * D[5] + w2 * D[8];
							double nx = w0 * D[9] + w1 * D[12] + w2 * D[15], ny = w0 * D[10] + w1 * D[13] + w2 * D[16], nz = w0 * D[11] + w1 * D[14] + w2 * D[17], nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
							if( nl > 0.0001 ) { p.NX = nx / nl; p.NY = ny / nl; p.NZ = nz / nl; } else { p.NX = s0.NX; p.NY = s0.NY; p.NZ = s0.NZ; }
							p.Plane = s0.Plane; p.TriIdx = s0.TriIdx;
							rgb = new double[3];
							foreach( LmLight L in Lights ) S.Direct( p, L, rgb, true );
							if( SkyH != null ) S.Sky( p, SkyH, SkyZ, fSkyIntens, rgb, true );
						}
					}
					int[] t = LmScene.Texel( new[] { rgb[0] + Ind[0], rgb[1] + Ind[1], rgb[2] + Ind[2] }, null );
					for( int c = 0; c < 3; c++ ) Sum[c] += t[c];
				}
				int[] r = new int[3];
				for( int c = 0; c < 3; c++ ) r[c] = Math.Max( Sum[c] / 9, Floor != null ? Floor[c] : 0 );
				T[k] = r;
			} );
			return T;
		}

		static List<LmFitLight> _Copy( List<LmFitLight> L ) {
			return L.Select( f => new LmFitLight { Type = f.Type, X = f.X, Y = f.Y, Z = f.Z, DX = f.DX, DY = f.DY, DZ = f.DZ, Inner = f.Inner, Outer = f.Outer, R = f.R, A = (double[])f.A.Clone(), Keep = f.Keep } ).ToList();
		}

		// lmloop (see the header)...
		public static int Loop( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nRounds = Opt( "-rounds" ) != null ? int.Parse( Opt( "-rounds" ) ) : 8;
			int nCap = Opt( "-new" ) != null ? int.Parse( Opt( "-new" ) ) : 60;
			double fDamp = Opt( "-damping" ) != null ? double.Parse( Opt( "-damping" ), IC ) : 0.7;
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 300000;
			bool bTexelsOnly = asArgs.Contains( "-texelsonly" );
			using( Mst R = new Mst( asArgs[1] ) ) {
				XbWorld w = XbWorld.Read( R, R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) ) );
				var Objects = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				DateTime tAll = DateTime.Now;
				LmScene S = LmScene.Build( R, w, Objects, nSamples );
				if( Opt( "-source" ) != null ) S.Bvh.Off = LightBlock.SourceOff( S, w, ApeFile.Read( File.ReadAllBytes( Opt( "-source" ) ) ) );
				else if( Opt( "-clear" ) != null ) S.Bvh.Off = LightFitCmd.ClearOff( S, Opt( "-clear" ) );
				List<LmLight> Kept = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) != 0 ).Select( x => LmLight.FromApe( Decompile.Light( x, "" ) ) ).Where( l => l.Type != 3 ).ToList();
				int[] Floor; double[] SkyH, SkyZ;
				List<LmFitLight> Cur = LightRefine.Read( asArgs[3], out Floor, out SkyH, out SkyZ );
				if( SkyH == null ) { SkyH = new double[3]; SkyZ = new double[3]; }
				// (-keepin: the input lights stay as they are (Refit, the hot guard and the pruning leave them); only new lights are fitted)...
				if( asArgs.Contains( "-keepin" ) ) foreach( LmFitLight f in Cur ) f.Keep = true;
				int N = S.Samples.Count;
				Console.WriteLine( "{0}: {1} samples, {2} kept bake lights, {3} occluders not blocking, {4} lights in; {5:0} s", asArgs[2], N, Kept.Count, S.Bvh.Off != null ? S.Bvh.Off.Count : 0, Cur.Count, (DateTime.Now - tAll).TotalSeconds );
				double fBest = double.MaxValue, fStep = 1;
				int nBestRound = 0;
				List<LmFitLight> Best = null; double[] BestH = null, BestZ = null; int[][] BestT = null;
				for( int r = 1; r <= nRounds; r++ ) {
					DateTime t0 = DateTime.Now;
					List<ApeLight> Ape;
					List<LmLight> Bake = LightFitter.ToLights( Cur, out Ape );
					Bake.AddRange( Kept );
					bool bSky = SkyH.Concat( SkyZ ).Max() > 0.004;
					double[][] D = Direct( S, Bake, bSky ? SkyH : null, SkyZ, 1.0 );
					int[][] T = Texels( S, D, D, Bake, bSky ? SkyH : null, SkyZ, 1.0, Floor, true );
					// (-texelsonly: the score and the fit leave out the samples of triangles too small for a texel, which pasm
					// fills from neighbouring texels and this bake can't follow: 28 RMS against pasm on Corrosion's, 3 elsewhere)
					double[] Sq = new double[3];
					int nScored = 0;
					for( int k = 0; k < N; k++ ) {
						LmSample s = S.Samples[k];
						if( bTexelsOnly && s.U < 0 ) continue;
						nScored++;
						int[] o = { s.R, s.G, s.B };
						for( int c = 0; c < 3; c++ ) { double d = T[k][c] - o[c]; Sq[c] += d * d; }
					}
					nScored = Math.Max( 1, nScored );
					double fScore = (Math.Sqrt( Sq[0] / nScored ) + Math.Sqrt( Sq[1] / nScored ) + Math.Sqrt( Sq[2] / nScored )) / 3;
					double fBakeSecs = (DateTime.Now - t0).TotalSeconds;
					string sWas = Best == null ? "" : string.Format( IC, " (best {0:0.00}, round {1})", fBest, nBestRound );
					if( fScore <= fBest * 1.005 ) {
						if( fScore < fBest ) { fBest = fScore; nBestRound = r; }
						Best = _Copy( Cur ); BestH = (double[])SkyH.Clone(); BestZ = (double[])SkyZ.Clone(); BestT = T;
						LightsFile.Write( asArgs[4], asArgs[2], Floor, BestH, BestZ, Ape );
						Console.WriteLine( string.Format( IC, "  round {0}: {1:0.00}{2} with {3} lights; bake {4:0} s", r, fScore, sWas, Ape.Count, fBakeSecs ) );
					} else {
						// (worse: from the best again, smaller steps)
						fStep = Math.Max( 1.0 / 16, fStep / 2 ); nCap = Math.Max( 10, nCap / 2 );
						Console.WriteLine( string.Format( IC, "  round {0}: {1:0.00}, worse{2}: from its lights again, step x{3}, up to {4} new; bake {5:0} s", r, fScore, sWas, fStep, nCap, fBakeSecs ) );
						// (the lights that baked worse, for looking at: <lights out>.worse)
						LightsFile.Write( asArgs[4] + ".worse", asArgs[2], Floor, SkyH, SkyZ, Ape );
						Cur = _Copy( Best ); SkyH = (double[])BestH.Clone(); SkyZ = (double[])BestZ.Clone(); T = BestT;
					}
					if( r == nRounds ) break;
					// The refinement, against this bake (the best's when reverting)...
					t0 = DateTime.Now;
					LightFitter F = new LightFitter( S, Kept );
					F.Floor = Floor;
					F.FitSky = !asArgs.Contains( "-nosky" );
					F.FitSpots = !asArgs.Contains( "-nospots" );
					LightFitter.NoHotGuard = asArgs.Contains( "-nohotguard" );
					F.Damping = fDamp * fStep;
					// (-localshare / -mingain: how much a new light must explain where it shines / of the error, as lmrefine's)...
					if( Opt( "-localshare" ) != null ) F.LocalShare = double.Parse( Opt( "-localshare" ), IC );
					if( Opt( "-mingain" ) != null ) F.MinGain = double.Parse( Opt( "-mingain" ), IC );
					F.Verbose = asArgs.Contains( "-v" );
					double[][] Reb = { new double[N], new double[N], new double[N] };
					for( int k = 0; k < N; k++ ) for( int c = 0; c < 3; c++ ) Reb[c][k] = T[k][c] / 255.0;
					bool[] Have = Enumerable.Range( 0, N ).Select( k => !bTexelsOnly || S.Samples[k].U >= 0 ).ToArray();
					F.InitRefine( Reb, Have, Cur, SkyH, SkyZ );
					int nAdded = F.Refine( nCap, 4.0 / 255 );
					Cur = F.Lights; SkyH = F.SkyH; SkyZ = F.SkyZ;
					Console.WriteLine( string.Format( IC, "    refined: {0} lights ({1:+0;-0;0}); {2:0} s", Cur.Count, nAdded, (DateTime.Now - t0).TotalSeconds ) );
				}
				Console.WriteLine( string.Format( IC, "{0}: best {1:0.00} at round {2}; {3:0} s in all; lights in {4}", asArgs[2], fBest, nBestRound, (DateTime.Now - tAll).TotalSeconds, asArgs[4] ) );
			}
			return 0;
		}

		// A lights file (lmfit's format) as bake lights, its floor and sky...
		public static List<LmLight> ReadLights( string sFile, out int[] Floor, out double[] SkyH, out double[] SkyZ ) {
			List<ApeLight> Ape = LightsFile.ParseLights( sFile, out Floor, out SkyH, out SkyZ );
			// (a file with an ambient light of its own, as a world's data file has its lmambient line, gets its floor from it as
			// pasm does (LmLight.AmbientFloor: lightmap ambients only, the last one), not from the header's; and only lights pasm
			// is given count: the lightmap flag 0x20 without light-self 0x2, as lmfit's lines all have)...
			if( Ape.Any( l => l.Type == 3 && (l.Flags & 0x20) != 0 && (l.Flags & 0x2) == 0 ) ) Floor = LmLight.AmbientFloor( Ape );
			return Ape.Where( l => l.Type != 3 && (l.Flags & 0x20) != 0 && (l.Flags & 0x2) == 0 ).Select( LmLight.FromApe ).ToList();
		}

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 300000;
			// (the indirect pass only with -bounce: measured against pasm's bakes it makes the match a little worse on
			// every world tried, so it doesn't yet do what pasm's does)
			int nShots = !asArgs.Contains( "-bounce" ) ? 0 : Opt( "-shots" ) != null ? int.Parse( Opt( "-shots" ) ) : SHOTS;
			double fMul = Opt( "-mul" ) != null ? double.Parse( Opt( "-mul" ), IC ) : MUL;
			int nReb = Array.IndexOf( asArgs, "-rebuilt" );
			// (-texelsonly: every RMS leaves out the samples of triangles too small for a texel, as lmloop's can)...
			bool bTexelsOnly = asArgs.Contains( "-texelsonly" );
			LmBvh.NoMasks = asArgs.Contains( "-nomasks" );
			LmBvh.NoEdgeRule = asArgs.Contains( "-noedgerule" );
			LmBvh.SimpleEdges = asArgs.Contains( "-simpleedges" );
			LmScene.KeepAddCasters = asArgs.Contains( "-keepadd" );
			LmScene.CastNoDraw = asArgs.Contains( "-castnodraw" );
			LmBvh.MaskBottomLeft = asArgs.Contains( "-maskbottomleft" );
			// (tests of the rules taken from the 2003 pasm on 12/03: -masktint the corner colour x tint through masks,
			// -compiledcasters no NO_DRAW object triangles from the local .ape, -keepdups every light even a duplicate)
			LmBvh.MaskTint = asArgs.Contains( "-masktint" );
			LmScene.CompiledCastersOnly = asArgs.Contains( "-compiledcasters" );
			LmLight.KeepDuplicates = asArgs.Contains( "-keepdups" );
			ShowShots = asArgs.Contains( "-shooters" );
			using( Mst R = new Mst( asArgs[1] ) ) {
				XbWorld w = XbWorld.Read( R, R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) ) );
				var Objects = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				DateTime t0 = DateTime.Now;
				// (-source with PASMRASTER=1: texels owned and edges linked in the source's triangle order, as pasm's; -masterorder:
				// the master's compiled order, as before 12/24; -masteredges: only the edge links in it)
				ApeFile Src = Opt( "-source" ) != null ? ApeFile.Read( File.ReadAllBytes( Opt( "-source" ) ) ) : null;
				LmScene.OrderSource = LmScene.PasmRaster && !asArgs.Contains( "-masterorder" ) ? Src : null;
				LmScene.MasterEdges = asArgs.Contains( "-masteredges" );
				LmScene S = LmScene.Build( R, w, Objects, nSamples );
				if( S.SourceOrderStats != null ) Console.WriteLine( "  " + S.SourceOrderStats );
				// (-orderdump <file>: each lightmapped triangle in the order its texels were taken, its lightmap, source index and corners)
				if( Opt( "-orderdump" ) != null ) {
					File.WriteAllLines( Opt( "-orderdump" ), Enumerable.Range( 0, S.TriData.Count ).Select( t => { int r; return string.Format( IC, "{0}\t{1}\t{2}\t{3}", t, S.TriTex[t].Name,
						S.TriRank.TryGetValue( t, out r ) ? r : -1, string.Join( ",", S.TriData[t].Take( 9 ).Select( x => x.ToString( "R", IC ) ) ) ); } ) );
				}
				// -source <wld>: the source's *nolmblock / *nolmuse occluders out of the shadows, as pasm had them...
				if( Src != null ) {
					S.Bvh.Off = LightBlock.SourceOff( S, w, Src );
					Console.WriteLine( "  {0} occluders not blocking (the source's): {1}", S.Bvh.Off.Count, string.Join( ", ", S.Bvh.Off.Select( g => S.GroupNames[g] ) ) );
				}
				if( asArgs.Contains( "-masks" ) ) {
					// (each transparency mask: its texture, and how many caster triangles use it)
					for( int k = 0; k < S.Bvh.Masks.Count; k++ ) {
						XbTex M = S.Bvh.Masks[k];
						int n0 = M.ARGB.Count( c => (c >> 24) == 0 ), n255 = M.ARGB.Count( c => (c >> 24) == 0xff );
						Console.WriteLine( "  mask {0,-20} {1} {2}x{3}: alpha 0 {4:0%}, partial {5:0%}, 255 {6:0%}; {7} triangles; a ray keeps {8:0.##}/{9:0.##}/{10:0.##} ({11})", M.Name, M.Format, M.Width, M.Height,
							(double)n0 / M.ARGB.Length, (double)(M.ARGB.Length - n0 - n255) / M.ARGB.Length, (double)n255 / M.ARGB.Length, S.Bvh.MaskOf.Count( m => m == k ),
								S.Bvh.MaskRGB[k * 3], S.Bvh.MaskRGB[k * 3 + 1], S.Bvh.MaskRGB[k * 3 + 2], k < S.Bvh.MaskLocal.Count && S.Bvh.MaskLocal[k] ? "the local TGA's texel" : "the master's texel" );
					}
				}
				int[] Floor; double[] SkyH, SkyZ;
				List<LmLight> Lights = ReadLights( asArgs[3], out Floor, out SkyH, out SkyZ );
				List<LmLight> Kept = w.Lights.Concat( w.Meshes.SelectMany( m => m.Lights ) ).Where( x => (x.Flags & 0x200) != 0 ).Select( x => LmLight.FromApe( Decompile.Light( x, "" ) ) ).Where( l => l.Type != 3 ).ToList();
				Lights.AddRange( Kept );
				int nAll = Lights.Count;
				Lights = LmLight.Dedup( Lights );
				Console.WriteLine( "{0}: {1} samples; {2} lights ({3} kept bake lights{4}), floor {5}/{6}/{7}, sky {8}; scene {9:0.0} s; {10} NO_DRAW object triangles", asArgs[2], S.Samples.Count, Lights.Count, Kept.Count,
					nAll > Lights.Count ? string.Format( "; {0} duplicates dropped, as pasm's FindLight", nAll - Lights.Count ) : "", Floor[0], Floor[1], Floor[2], SkyH != null ? "yes" : "none", (DateTime.Now - t0).TotalSeconds, S.NoDrawCasters );
				// -hot: the lights that make the hottest texels (pasm's bounce shoots the hottest; one right against a
				// surface floods everything near it), each light's own hottest texel among the samples...
				if( asArgs.Contains( "-hot" ) ) {
					var Hot = new List<Tuple<double, string>>();
					foreach( LmLight L in Lights.Where( l => l.Type != 2 ) ) {
						double fBest = 0, fDist = 0; LmSample Best = null;
						foreach( LmSample s in S.Samples ) {
							double dx = s.X - L.X, dy = s.Y - L.Y, dz = s.Z - L.Z, d2 = dx * dx + dy * dy + dz * dz;
							if( d2 > 64 * 64 ) continue;
							double[] rgb = new double[3];
							if( !S.Direct( s, L, rgb, true ) ) continue;
							double f = rgb[0] + rgb[1] + rgb[2];
							if( f > fBest ) { fBest = f; Best = s; fDist = Math.Sqrt( d2 ); }
						}
						if( Best != null ) Hot.Add( Tuple.Create( fBest, string.Format( IC, "{0,-12} at ({1:0.#}, {2:0.#}, {3:0.#}): its hottest texel {4:0.###} away, radiance {5:0.#} (r + g + b)",
							L.Name ?? "(light)", L.X, L.Y, L.Z, fDist, fBest ) ) );
					}
					foreach( var h in Hot.OrderByDescending( h => h.Item1 ).Take( 12 ) ) Console.WriteLine( "  " + h.Item2 );
				}
				// -blockers: for the lights file's strongest sun, each occluder's shadows on texels facing it, split by
				// what retail shows there: bright (over the median of the sun-facing texels within 8 units, i.e. retail has
				// no shadow there) or dark. An occluder whose shadows retail mostly doesn't have likely didn't block in the
				// original (*nolmblock)...
				if( asArgs.Contains( "-blockers" ) ) {
					LmLight Sun = Lights.Where( l => l.Type == 2 ).OrderByDescending( l => l.CR + l.CG + l.CB ).FirstOrDefault();
					if( Sun != null ) {
						int N0 = S.Samples.Count;
						double[] Lum = S.Samples.Select( s => 0.3 * s.R + 0.59 * s.G + 0.11 * s.B ).ToArray();
						int[] Blk = new int[N0];
						bool[] Facing = new bool[N0];
						Parallel.For( 0, N0, i => {
							LmSample s = S.Samples[i];
							Blk[i] = -2;
							if( -(Sun.DX * s.NX + Sun.DY * s.NY + Sun.DZ * s.NZ) <= 0.05 ) return;
							Facing[i] = true;
							Blk[i] = S.Bvh.Blocker( s.X, s.Y, s.Z, -Sun.DX * 1e8, -Sun.DY * 1e8, -Sun.DZ * 1e8, 0.5 / 1e8, 1.0, s.Plane, -1, S.TriOf( s ) );
						} );
						// (the neighbourhood median of retail's brightness over sun-facing texels: a grid of 8-unit cells)
						var Cells = new Dictionary<long, List<double>>();
						Func<LmSample, long> Cell = s => ((long)Math.Floor( s.X / 8 ) & 0xfffff) << 40 | ((long)Math.Floor( s.Y / 8 ) & 0xfffff) << 20 | ((long)Math.Floor( s.Z / 8 ) & 0xfffff);
						for( int i = 0; i < N0; i++ ) if( Facing[i] ) { List<double> L; long k = Cell( S.Samples[i] ); if( !Cells.TryGetValue( k, out L ) ) Cells[k] = L = new List<double>(); L.Add( Lum[i] ); }
						var Med = Cells.ToDictionary( kv => kv.Key, kv => { var a = kv.Value.OrderBy( v => v ).ToList(); return a[a.Count / 2]; } );
						var Tally = new Dictionary<int, int[]>();
						for( int i = 0; i < N0; i++ ) {
							if( !Facing[i] || Blk[i] < 0 ) continue;
							int[] t;
							if( !Tally.TryGetValue( Blk[i], out t ) ) Tally[Blk[i]] = t = new int[2];
							t[Lum[i] >= Med[Cell( S.Samples[i] )] ? 0 : 1]++;
						}
						Console.WriteLine( "  the sun's occluders, by texels they shade (retail bright there / dark):" );
						foreach( var kv in Tally.OrderByDescending( kv => kv.Value[0] + kv.Value[1] ).Take( 25 ) )
							Console.WriteLine( string.Format( IC, "    {0,-28} {1,7} {2,7}  ({3:0%} bright){4}", S.GroupNames[kv.Key], kv.Value[0], kv.Value[1], (double)kv.Value[0] / (kv.Value[0] + kv.Value[1]),
								S.Bvh.Off != null && S.Bvh.Off.Contains( kv.Key ) ? " (already not blocking)" : "" ) );
					}
				}
				// -why x y z: at the texel nearest there, what blocks each light that would reach it...
				int nWhy = Array.IndexOf( asArgs, "-why" );
				if( nWhy > 0 ) {
					double qx = double.Parse( asArgs[nWhy + 1], IC ), qy = double.Parse( asArgs[nWhy + 2], IC ), qz = double.Parse( asArgs[nWhy + 3], IC );
					LmSample s = S.Samples.OrderBy( x => (x.X - qx) * (x.X - qx) + (x.Y - qy) * (x.Y - qy) + (x.Z - qz) * (x.Z - qz) ).First();
					Console.WriteLine( string.Format( IC, "  texel at ({0:0.##}, {1:0.##}, {2:0.##}) normal ({3:0.###}, {4:0.###}, {5:0.###}), retail {6}/{7}/{8}", s.X, s.Y, s.Z, s.NX, s.NY, s.NZ, s.R, s.G, s.B ) );
					foreach( LmLight L in Lights ) {
						double vx, vy, vz, t0w = 0.001;
						if( L.Type == 2 ) { vx = -L.DX * 1e8; vy = -L.DY * 1e8; vz = -L.DZ * 1e8; t0w = 0.5 / 1e8; }
						else {
							vx = L.X - s.X; vy = L.Y - s.Y; vz = L.Z - s.Z;
							if( Math.Abs( vx ) >= L.Att * 2 || Math.Abs( vy ) >= L.Att * 2 || Math.Abs( vz ) >= L.Att * 2 ) continue;
						}
						double c = (vx * s.NX + vy * s.NY + vz * s.NZ) / Math.Sqrt( vx * vx + vy * vy + vz * vz );
						if( c <= 0 ) continue;
						double[] rgb = new double[3];
						bool bLit = S.Direct( s, L, rgb, false );
						if( !bLit || rgb.Max() * 255 < 1 ) continue;
						int g = S.Bvh.Blocker( s.X, s.Y, s.Z, vx, vy, vz, t0w, 1.0, s.Plane, -1, S.TriOf( s ) );
						// (a light that isn't blocked outright can still come through masks only in part: say how much, and
						// through what, since the bake multiplies it in)
						string sHow = g >= 0 ? "blocked by " + S.GroupNames[g] : "reaches it";
						if( g < 0 ) {
							double fT = S.Bvh.Transmit( s.X, s.Y, s.Z, vx, vy, vz, t0w, 1.0, s.Plane, S.TriOf( s ) );
							if( fT < 0.995 ) {
								var H = S.Bvh.Hits( s.X, s.Y, s.Z, vx, vy, vz, t0w, 1.0, s.Plane, S.TriOf( s ) );
								sHow = string.Format( IC, "only {0:0%} of it reaches it, through {1}", fT, string.Join( ", ", H.Select( h => S.GroupNames[h[0]] + (h[1] >= 0 ? " (mask " + S.Bvh.Masks[h[1]].Name + ")" : "") ).Distinct() ) );
							}
						}
						Console.WriteLine( string.Format( IC, "    {0,-12} would add {1:0}/{2:0}/{3:0}: {4}", L.Name ?? "(light)", rgb[0] * 255, rgb[1] * 255, rgb[2] * 255, sHow ) );
					}
				}
				t0 = DateTime.Now;
				double[][] Direct0 = Direct( S, Lights, SkyH, SkyZ, 1.0 );
				double fDirect = (DateTime.Now - t0).TotalSeconds;
				double[][] Illum = Direct0.Select( a => (double[])a.Clone() ).ToArray();
				t0 = DateTime.Now;
				int nDone = nShots > 0 ? Bounce( S, Illum, nShots, fMul ) : 0;
				double fBounce = (DateTime.Now - t0).TotalSeconds;
				int N = S.Samples.Count;
				// (-ldump <file>: every sample's map, texel, retail colour and each light's own direct contribution (shadowed,
				// unfiltered, x255, where over 0.5), then the indirect light as one more "light" named bounce, for refits
				// against pasm's .lmv)...
				if( Opt( "-ldump" ) != null ) {
					string[] Lines = new string[N];
					Parallel.For( 0, N, k => {
						LmSample s = S.Samples[k];
						var sb = new System.Text.StringBuilder();
						sb.Append( string.Format( IC, "{0} {1} {2} {3} {4} {5}", S.TexNames[s.Tex], s.U, s.V, s.R, s.G, s.B ) );
						for( int j = 0; j < Lights.Count; j++ ) {
							double[] rgb = new double[3];
							S.Direct( s, Lights[j], rgb, true );
							if( rgb.Max() * 255 > 0.5 ) sb.Append( string.Format( IC, " {0}:{1:0.#}/{2:0.#}/{3:0.#}", j, rgb[0] * 255, rgb[1] * 255, rgb[2] * 255 ) );
						}
						if( SkyH != null ) {
							double[] rgb = new double[3];
							S.Sky( s, SkyH, SkyZ, 1.0, rgb, true );
							if( rgb.Max() * 255 > 0.5 ) sb.Append( string.Format( IC, " sky:{0:0.#}/{1:0.#}/{2:0.#}", rgb[0] * 255, rgb[1] * 255, rgb[2] * 255 ) );
						}
						double[] ind = { (Illum[k][0] - Direct0[k][0]) * 255, (Illum[k][1] - Direct0[k][1]) * 255, (Illum[k][2] - Direct0[k][2]) * 255 };
						if( ind.Max() > 0.5 ) sb.Append( string.Format( IC, " {0}:{1:0.#}/{2:0.#}/{3:0.#}", Lights.Count, ind[0], ind[1], ind[2] ) );
						Lines[k] = sb.ToString();
					} );
					File.WriteAllLines( Opt( "-ldump" ), new[] { "# lights: " + string.Join( " ", Lights.Select( l => l.Name ?? "-" ) ) + " bounce" }.Concat( Lines ) );
				}
				if( asArgs.Contains( "-ldumponly" ) ) return 0;
				t0 = DateTime.Now;
				var Variants = new List<Tuple<string, int[][]>> {
					Tuple.Create( "direct, unfiltered", Texels( S, Direct0, Direct0, Lights, SkyH, SkyZ, 1.0, Floor, false ) ),
					Tuple.Create( "direct, 3x3 filter", Texels( S, Direct0, Direct0, Lights, SkyH, SkyZ, 1.0, Floor, true ) ),
					Tuple.Create( string.Format( "+ {0} indirect shot{1}, 3x3 filter", nDone, nDone == 1 ? "" : "s" ), Texels( S, Direct0, Illum, Lights, SkyH, SkyZ, 1.0, Floor, true ) ) };
				Console.WriteLine( string.Format( IC, "  direct {0:0.0} s, {1} shots of indirect light (x{2}) {3:0.0} s, texels {4:0.0} s", fDirect, nDone, fMul, fBounce, (DateTime.Now - t0).TotalSeconds ) );
				Func<Func<int, int[]>, Func<int, int[]>, string> Rms = ( A, B ) => {
					double[] Sq = new double[3], Sm = new double[3]; int n = 0;
					for( int k = 0; k < N; k++ ) {
						if( bTexelsOnly && S.Samples[k].U < 0 ) continue;
						int[] a = A( k ), b = B( k );
						if( a == null || b == null ) continue;
						n++;
						for( int c = 0; c < 3; c++ ) { double d = a[c] - b[c]; Sq[c] += d * d; Sm[c] += d; }
					}
					n = Math.Max( 1, n );
					return string.Format( IC, "RMS {0:0.0}/{1:0.0}/{2:0.0} (mean {3:0.0}), mean difference {4:+0.0;-0.0}/{5:+0.0;-0.0}/{6:+0.0;-0.0} over {7} texels",
						Math.Sqrt( Sq[0] / n ), Math.Sqrt( Sq[1] / n ), Math.Sqrt( Sq[2] / n ), (Math.Sqrt( Sq[0] / n ) + Math.Sqrt( Sq[1] / n ) + Math.Sqrt( Sq[2] / n )) / 3, Sm[0] / n, Sm[1] / n, Sm[2] / n, n );
				};
				Func<int, int[]> Retail = k => new[] { S.Samples[k].R, S.Samples[k].G, S.Samples[k].B };
				foreach( var V in Variants ) Console.WriteLine( "  {0,-34} against retail: {1}", V.Item1, Rms( k => V.Item2[k], Retail ) );
				// (-vertsamples: the last variant on the vertex samples alone and on the texels alone; -vertdump <csv>: each
				// vertex sample once, where it is, retail's colour and this bake's)...
				if( S.VertCount > 0 ) {
					int nVTex = S.TexNames.IndexOf( "(vertex)" );
					int[][] Last = Variants[Variants.Count - 1].Item2;
					Console.WriteLine( "  {0,-34} against retail: {1}", "  vertex samples only", Rms( k => S.Samples[k].Tex == nVTex ? Last[k] : null, Retail ) );
					Console.WriteLine( "  {0,-34} against retail: {1}", "  texels only", Rms( k => S.Samples[k].Tex != nVTex ? Last[k] : null, Retail ) );
					string sVDump = Opt( "-vertdump" );
					if( sVDump != null ) {
						using( StreamWriter W = new StreamWriter( sVDump ) ) {
							W.WriteLine( "x,y,z,nx,ny,nz,rR,rG,rB,oR,oG,oB,group" );
							HashSet<LmSample> Once = new HashSet<LmSample>();
							for( int k = 0; k < N; k++ ) {
								LmSample s = S.Samples[k];
								if( s.Tex != nVTex || !Once.Add( s ) ) continue;
								W.WriteLine( string.Format( IC, "{0:0.##},{1:0.##},{2:0.##},{3:0.###},{4:0.###},{5:0.###},{6},{7},{8},{9},{10},{11},{12}", s.X, s.Y, s.Z, s.NX, s.NY, s.NZ, s.R, s.G, s.B, Last[k][0], Last[k][1], Last[k][2], s.TriKey.Split( '|' )[1] ) );
							}
						}
					}
				}
				if( nReb > 0 ) {
					using( Mst B = new Mst( asArgs[nReb + 1] ) ) {
						XbWorld wb = XbWorld.Read( B, B.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[nReb + 2], StringComparison.OrdinalIgnoreCase ) ) );
						var Lit = LightRefine.Lit( B, wb );
						int[][] P = new int[N][];
						for( int k = 0; k < N; k++ ) {
							LmSample s = S.Samples[k];
							Tuple<XbTex, double[]> t;
							if( !Lit.TryGetValue( s.TriKey, out t ) ) continue;
							double[] uv = t.Item2, b = s.Bary;
							double[] c = LightRefine.Sample( t.Item1, b[0] * uv[0] + b[1] * uv[2] + b[2] * uv[4], b[0] * uv[1] + b[1] * uv[3] + b[2] * uv[5] );
							P[k] = new[] { (int)Math.Round( c[0] ), (int)Math.Round( c[1] ), (int)Math.Round( c[2] ) };
						}
						Console.WriteLine( "  {0,-34} against retail: {1}", "pasm's bake", Rms( k => P[k], Retail ) );
						foreach( var V in Variants ) Console.WriteLine( "  {0,-34} against pasm's:  {1}", V.Item1, Rms( k => V.Item2[k], k => P[k] ) );
						// -dump <csv>: per texel, where it is, retail, pasm's and this bake's (the last variant), the nearest light...
						string sDump = Opt( "-dump" );
						if( sDump != null ) {
							int[][] Last = Variants[Variants.Count - 1].Item2;
							using( StreamWriter W = new StreamWriter( sDump ) ) {
								W.WriteLine( "x,y,z,nx,ny,nz,rR,rG,rB,pR,pG,pB,oR,oG,oB,dLight,u,k" );
								for( int k = 0; k < N; k++ ) {
									if( P[k] == null ) continue;
									LmSample s = S.Samples[k];
									double d = Lights.Where( l => l.Type != 2 ).Select( l => Math.Sqrt( (l.X - s.X) * (l.X - s.X) + (l.Y - s.Y) * (l.Y - s.Y) + (l.Z - s.Z) * (l.Z - s.Z) ) ).DefaultIfEmpty( -1 ).Min();
									W.WriteLine( string.Format( IC, "{0:0.##},{1:0.##},{2:0.##},{3:0.###},{4:0.###},{5:0.###},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15:0.#},{16},{17}", s.X, s.Y, s.Z, s.NX, s.NY, s.NZ, s.R, s.G, s.B, P[k][0], P[k][1], P[k][2], Last[k][0], Last[k][1], Last[k][2], d, s.U, k ) );
								}
							}
						}
					}
				}
			}
			return 0;
		}
	}
}
