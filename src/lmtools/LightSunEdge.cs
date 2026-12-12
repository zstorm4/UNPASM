//////////////////////////////////////////////////////////////////////////////////////
// LightSunEdge.cs - a sun's direction from its shadow edges in the retail lightmaps.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The model's own sun fit (LightFitter.FindSun) rests on smooth shading, which the light
// it leaves out (pasm's indirect light, lamps not yet fitted, the sky) biases: Corrosion's
// came out 1.9 degrees off, and 2 degrees moves every long shadow edge (bake RMS 3.6 ->
// 12). pasm's own search (sun_search.sh) costs a bake a step, and it can't see a sun the
// refinement has faded (we01's). Here only differences between neighbouring texels count:
// for each pair of texels side by side in a lightmap (and in the world), retail's
// difference against the sun's own (cos x visible by pasm's ray rules, through pasm's 3x3
// filter over the lightmap), fitted per channel through 0. Smooth light from anything else
// cancels in the differences; what's left is the shadow edges. The direction kept is the
// one whose edges explain most of retail's (gain = sum over channels of (sum dm do)^2 /
// sum dm^2, positive slopes only): a grid of +-span degrees about the start, then a
// pattern search down to 0.01 degrees.
//
// lmsunedge <retail mst> <world> <lights in> <lights out> [-rank k] [-span degrees]
//   [-step degrees] [-source <wld> | -clear <world>_recover.txt] [-ref x y z] [-v]
// The lights file's k-th strongest sun (intensity x its brightest colour, as sun_search.sh
// ranks them) turned to the direction found; every other line as it was. -ref: a known
// direction (a sourced world's real sun) to report the angle to.
//
// [-subsample n [-ssoff corner|center|flipv]] [-nosearch]: the sun's own edges as pasm makes them with
// light_map_subsample on (LightingSolution.cpp: n = (int)(lumel size x the setting), 2-64): each
// texel the mean of n x n points (Radiosity.cpp Rasterize_SubSample: texel x's at x + a/n, a = 0..n-1,
// along the lightmap's u and v; AveSubSamples) and no 3x3 filter (LightMapTex.cpp runs BlurFilter only
// at 0). -ssoff: where those points sit against the texel centre the samples are at: from it (corner,
// pasm's own), about it (center), or from it with v the other way (flipv). -nosearch: the gain at the
// lights file's direction only (to compare the two ways a bake could have been made).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Unpasm {

	static class LmSunEdge {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		static string[] _Fields( string s ) { return s.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries ); }

		// (a sun line's strength: intensity x its brightest colour)...
		static double _Strength( string[] f ) {
			return double.Parse( f[12], IC ) * Math.Max( double.Parse( f[9], IC ), Math.Max( double.Parse( f[10], IC ), double.Parse( f[11], IC ) ) );
		}

		static double[] _Unit( double[] v ) {
			double l = Math.Sqrt( v[0] * v[0] + v[1] * v[1] + v[2] * v[2] );
			return new[] { v[0] / l, v[1] / l, v[2] / l };
		}

		static double _Degrees( double[] a, double[] b ) {
			double d = Math.Max( -1, Math.Min( 1, a[0] * b[0] + a[1] * b[1] + a[2] * b[2] ) );
			return Math.Acos( d ) * 180 / Math.PI;
		}

		static long _Key( int nTex, int u, int v ) { return ((long)nTex << 40) | ((long)(v & 0xfffff) << 20) | (long)(u & 0xfffff); }

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nRank = Opt( "-rank" ) != null ? int.Parse( Opt( "-rank" ) ) : 1;
			double fSpan = Opt( "-span" ) != null ? double.Parse( Opt( "-span" ), IC ) : 4;
			double fGridStep = Opt( "-step" ) != null ? double.Parse( Opt( "-step" ), IC ) : 1;
			bool bVerbose = asArgs.Contains( "-v" );
			double[] Ref = null;
			int nRef = Array.IndexOf( asArgs, "-ref" );
			if( nRef > 0 ) Ref = _Unit( new[] { double.Parse( asArgs[nRef + 1], IC ), double.Parse( asArgs[nRef + 2], IC ), double.Parse( asArgs[nRef + 3], IC ) } );

			// The sun's line...
			string[] asLines = File.ReadAllLines( asArgs[3] );
			List<int> Suns = new List<int>();
			for( int i = 0; i < asLines.Length; i++ ) {
				if( asLines[i].StartsWith( "#" ) ) continue;
				string[] f = _Fields( asLines[i] );
				if( f.Length >= 13 && f[1] == "2" ) Suns.Add( i );
			}
			Suns = Suns.OrderByDescending( i => _Strength( _Fields( asLines[i] ) ) ).ToList();
			if( nRank < 1 || nRank > Suns.Count ) { Console.WriteLine( "{0}: no sun of rank {1}", asArgs[3], nRank ); return 1; }
			int nLine = Suns[nRank - 1];
			string[] F0 = _Fields( asLines[nLine] );
			double[] d0 = _Unit( new[] { double.Parse( F0[5], IC ), double.Parse( F0[6], IC ), double.Parse( F0[7], IC ) } );

			using( Mst R = new Mst( asArgs[1] ) ) {
				XbWorld w = XbWorld.Read( R.Read( R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) ) ) );
				var Objects = w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				DateTime t0 = DateTime.Now;
				LmScene S = LmScene.Build( R, w, Objects, 0 );
				if( Opt( "-source" ) != null ) S.Bvh.Off = LightBlock.SourceOff( S, w, ApeFile.Read( File.ReadAllBytes( Opt( "-source" ) ) ) );
				else if( Opt( "-clear" ) != null ) S.Bvh.Off = LightFitCmd.ClearOff( S, Opt( "-clear" ) );
				int N = S.Samples.Count;

				// Every texel (not the tiny triangles' points) by lightmap and position, and its size in the world...
				Dictionary<long, int> At = new Dictionary<long, int>();
				double[] Size = new double[N];
				double[][] UV = new double[N][];		// (a texel's step along u and along v in the world: 6 doubles)
				for( int i = 0; i < N; i++ ) {
					LmSample s = S.Samples[i];
					if( s.U < 0 || s.TriIdx < 0 ) continue;
					At[_Key( s.Tex, s.U, s.V )] = i;
					double[] D = S.TriData[s.TriIdx];
					double ux = D[18] * D[0] + D[19] * D[3] + D[20] * D[6], uy = D[18] * D[1] + D[19] * D[4] + D[20] * D[7], uz = D[18] * D[2] + D[19] * D[5] + D[20] * D[8];
					double vx = D[21] * D[0] + D[22] * D[3] + D[23] * D[6], vy = D[21] * D[1] + D[22] * D[4] + D[23] * D[7], vz = D[21] * D[2] + D[22] * D[5] + D[23] * D[8];
					Size[i] = Math.Max( Math.Sqrt( ux * ux + uy * uy + uz * uz ), Math.Sqrt( vx * vx + vy * vy + vz * vz ) );
					UV[i] = new[] { ux, uy, uz, vx, vy, vz };
				}
				// (-subsample n: the points of a texel, as fractions of a texel along u and v)...
				int nSub = Opt( "-subsample" ) != null ? int.Parse( Opt( "-subsample" ) ) : 0;
				string sSsOff = Opt( "-ssoff" ) ?? "corner";
				List<double[]> SubPts = new List<double[]>();
				for( int b = 0; b < nSub; b++ ) for( int a = 0; a < nSub; a++ ) {
					double fu = (double)a / nSub, fv = (double)b / nSub;
					if( sSsOff == "center" ) { fu += 0.5 / nSub - 0.5; fv += 0.5 / nSub - 0.5; }
					else if( sSsOff == "flipv" ) fv = -fv;
					SubPts.Add( new[] { fu, fv } );
				}
				List<int> Tx = At.Values.ToList();

				// Each texel's 3x3 in its lightmap (itself included), the neighbours that are near it in the world too (the
				// same chart: charts packed side by side aren't), and the pairs: each texel with the next along u and v...
				int[][] Nb = new int[N][];
				List<int> PA = new List<int>(), PB = new List<int>();
				// (-region x0 z0 x1 z1 [-ymin y] [-ymax y]: only pairs there, e.g. one floor whose shadows another light than
				// the world's sun may cast)...
				double[] Reg = null;
				int nReg = Array.IndexOf( asArgs, "-region" );
				if( nReg > 0 ) Reg = new[] { double.Parse( asArgs[nReg + 1], IC ), double.Parse( asArgs[nReg + 2], IC ), double.Parse( asArgs[nReg + 3], IC ), double.Parse( asArgs[nReg + 4], IC ),
					Opt( "-ymin" ) != null ? double.Parse( Opt( "-ymin" ), IC ) : double.MinValue, Opt( "-ymax" ) != null ? double.Parse( Opt( "-ymax" ), IC ) : double.MaxValue };
				foreach( int i in Tx ) {
					LmSample s = S.Samples[i];
					bool bInRegion = Reg == null || (s.X >= Reg[0] && s.X <= Reg[2] && s.Z >= Reg[1] && s.Z <= Reg[3] && s.Y >= Reg[4] && s.Y <= Reg[5]);
					List<int> L = new List<int>( 9 );
					double fMax2 = 4 * Size[i] * Size[i];
					for( int dv = -1; dv <= 1; dv++ ) for( int du = -1; du <= 1; du++ ) {
						int j;
						if( !At.TryGetValue( _Key( s.Tex, s.U + du, s.V + dv ), out j ) ) continue;
						if( j != i ) {
							LmSample t = S.Samples[j];
							double ex = t.X - s.X, ey = t.Y - s.Y, ez = t.Z - s.Z;
							if( ex * ex + ey * ey + ez * ez > fMax2 ) continue;
							if( bInRegion && ((du == 1 && dv == 0) || (du == 0 && dv == 1)) ) { PA.Add( i ); PB.Add( j ); }
						}
						L.Add( j );
					}
					Nb[i] = L.ToArray();
				}
				int nPairs = PA.Count;
				// (the texels the pairs need: themselves for the filtered value, their 3x3 for the rays; all of them without -region)
				List<int> PairTx = Reg == null ? Tx : PA.Concat( PB ).Distinct().ToList();
				List<int> RayTx = Reg == null ? Tx : PairTx.SelectMany( i => Nb[i] ).Distinct().ToList();

				// The ambient floor as LightFitter has it; a channel at the floor or saturated says nothing of an edge...
				int[] Floor = new int[3];
				for( int c = 0; c < 3; c++ ) {
					int[] H = new int[256];
					foreach( int i in Tx ) { LmSample s = S.Samples[i]; H[c == 0 ? s.R : c == 1 ? s.G : s.B]++; }
					int nMin = 0, nBelow = 0;
					while( nMin < 255 && H[nMin] < Tx.Count / 100 ) { nBelow += H[nMin]; nMin++; }
					Floor[c] = nMin < 128 && nBelow < Tx.Count / 50 ? nMin : 0;
				}
				double[][] Obs = new double[3][];
				bool[][] Use = new bool[3][];
				for( int c = 0; c < 3; c++ ) {
					Obs[c] = new double[N]; Use[c] = new bool[N];
					int q = c == 1 ? 4 : 8;
					foreach( int i in Tx ) {
						LmSample s = S.Samples[i];
						int o = c == 0 ? s.R : c == 1 ? s.G : s.B;
						Obs[c][i] = o / 255.0;
						Use[c][i] = o < 255 - q && o > Floor[c] + q;
					}
				}
				Console.WriteLine( string.Format( IC, "{0}: {1} texels, {2} pairs; floor {3}/{4}/{5}; scene {6:0.0} s", asArgs[2], Tx.Count, nPairs, Floor[0], Floor[1], Floor[2], (DateTime.Now - t0).TotalSeconds ) );

				// The gain of a direction (and the slopes: the sun's colour x intensity its edges say)...
				double[] M = new double[N], Mf = new double[N];
				double[] Slope = new double[3];
				int nEvals = 0;
				Func<double[], double> Gain = d => {
					nEvals++;
					if( nSub > 0 ) {
						// (subsampled: each texel its n x n points' mean, unfiltered)...
						Parallel.ForEach( PairTx, i => {
							LmSample s = S.Samples[i];
							double c = -(d[0] * s.NX + d[1] * s.NY + d[2] * s.NZ);
							if( c <= 0 ) { M[i] = Mf[i] = 0; return; }
							double[] A = UV[i], oTri = S.TriOf( s );
							double t = 0;
							foreach( double[] p in SubPts ) {
								t += S.Bvh.Transmit( s.X + p[0] * A[0] + p[1] * A[3], s.Y + p[0] * A[1] + p[1] * A[4], s.Z + p[0] * A[2] + p[1] * A[5],
									-d[0] * 1e8, -d[1] * 1e8, -d[2] * 1e8, 0.5 / 1e8, 1.0, s.Plane, oTri );
							}
							M[i] = Mf[i] = c * t / SubPts.Count;
						} );
					} else {
						Parallel.ForEach( RayTx, i => {
							LmSample s = S.Samples[i];
							double c = -(d[0] * s.NX + d[1] * s.NY + d[2] * s.NZ);
							M[i] = c <= 0 ? 0 : c * S.Through( s, -d[0] * 1e8, -d[1] * 1e8, -d[2] * 1e8, 0.5 / 1e8, 1.0 );
						} );
						Parallel.ForEach( PairTx, i => { double a = 0; foreach( int j in Nb[i] ) a += M[j]; Mf[i] = a / Nb[i].Length; } );
					}
					double fGain = 0;
					for( int c = 0; c < 3; c++ ) {
						double sxy = 0, sxx = 0;
						for( int k = 0; k < nPairs; k++ ) {
							int a = PA[k], b = PB[k];
							if( !Use[c][a] || !Use[c][b] ) continue;
							double dm = Mf[a] - Mf[b];
							if( dm == 0 ) continue;
							sxy += dm * (Obs[c][a] - Obs[c][b]); sxx += dm * dm;
						}
						Slope[c] = sxx > 0 ? sxy / sxx : 0;
						if( sxy > 0 ) fGain += sxy * sxy / sxx;
					}
					return fGain;
				};

				// (two axes square to the start, as sun_search.sh's Turn: a turn of a, b degrees about them)
				double[] U0, V0;
				if( Math.Abs( d0[1] ) < 0.9 ) U0 = _Unit( new[] { -d0[2], 0, d0[0] } ); else U0 = _Unit( new[] { 0, d0[2], -d0[1] } );
				V0 = new[] { d0[1] * U0[2] - d0[2] * U0[1], d0[2] * U0[0] - d0[0] * U0[2], d0[0] * U0[1] - d0[1] * U0[0] };
				Func<double, double, double[]> Dir = ( a, b ) => {
					double ta = Math.Tan( a * Math.PI / 180 ), tb = Math.Tan( b * Math.PI / 180 );
					return _Unit( new[] { d0[0] + ta * U0[0] + tb * V0[0], d0[1] + ta * U0[1] + tb * V0[1], d0[2] + ta * U0[2] + tb * V0[2] } );
				};
				t0 = DateTime.Now;
				double fStart = Gain( d0 );
				double[] SlopeStart = (double[])Slope.Clone();
				double fBest = fStart, fA = 0, fB = 0;
				if( asArgs.Contains( "-nosearch" ) ) fSpan = -1;
				for( double a = -fSpan; a <= fSpan + 1e-9; a += fGridStep ) for( double b = -fSpan; b <= fSpan + 1e-9; b += fGridStep ) {
					if( a == 0 && b == 0 ) continue;
					double g = Gain( Dir( a, b ) );
					if( bVerbose ) Console.WriteLine( string.Format( IC, "  ({0:+0.00;-0.00}, {1:+0.00;-0.00}): {2:0.0000}", a, b, g ) );
					if( g > fBest ) { fBest = g; fA = a; fB = b; }
				}
				double fGridSecs = (DateTime.Now - t0).TotalSeconds;
				for( double fStep = fSpan < 0 ? 0 : fGridStep / 2; fStep >= 0.01; ) {
					bool bMoved = false;
					foreach( double[] t in new[] { new[] { fStep, 0.0 }, new[] { -fStep, 0.0 }, new[] { 0.0, fStep }, new[] { 0.0, -fStep } } ) {
						double g = Gain( Dir( fA + t[0], fB + t[1] ) );
						if( g > fBest ) { fBest = g; fA += t[0]; fB += t[1]; bMoved = true; break; }
					}
					if( !bMoved ) fStep /= 2;
				}
				double[] d1 = Dir( fA, fB );
				Gain( d1 );
				// -dump <csv>: the pairs' texels at the direction found: where, the sun as the model has it (unfiltered,
				// filtered) and retail...
				if( Opt( "-dump" ) != null ) {
					using( StreamWriter W = new StreamWriter( Opt( "-dump" ) ) ) {
						W.WriteLine( "x,y,z,tex,u,v,m,mf,r,g,b" );
						foreach( int i in PairTx ) {
							LmSample s = S.Samples[i];
							W.WriteLine( string.Format( IC, "{0:0.##},{1:0.##},{2:0.##},{3},{4},{5},{6:0.###},{7:0.###},{8},{9},{10}", s.X, s.Y, s.Z, s.Tex, s.U, s.V, M[i], Mf[i], s.R, s.G, s.B ) );
						}
					}
				}
				Console.WriteLine( string.Format( IC, "  start ({0:0.00000}, {1:0.00000}, {2:0.00000}): gain {3:0.0000}, slopes {4:0.000}/{5:0.000}/{6:0.000}", d0[0], d0[1], d0[2], fStart, SlopeStart[0], SlopeStart[1], SlopeStart[2] ) );
				Console.WriteLine( string.Format( IC, "  found ({0:0.00000}, {1:0.00000}, {2:0.00000}): gain {3:0.0000}, slopes {4:0.000}/{5:0.000}/{6:0.000}; {7:0.00} degrees from the start; {8} bakes of the edges, {9:0} s",
					d1[0], d1[1], d1[2], fBest, Slope[0], Slope[1], Slope[2], _Degrees( d0, d1 ), nEvals, (DateTime.Now - t0).TotalSeconds ) );
				if( fSpan > 0 && (Math.Abs( fA ) >= fSpan - 1e-9 || Math.Abs( fB ) >= fSpan - 1e-9) ) Console.WriteLine( "  (at the grid's edge: a wider -span may find more)" );
				if( Ref != null ) Console.WriteLine( string.Format( IC, "  the reference: {0:0.00} degrees from the start, {1:0.00} from the direction found", _Degrees( Ref, d0 ), _Degrees( Ref, d1 ) ) );

				// -occluders: each occluder's own shadow edges at the direction found, i.e. the pairs where one texel is lit
				// and the other shaded by it (the first thing its sun ray meets): retail's step across them against the
				// model's, as a slope. Where an occluder blocked in the original, its edges show the sun's slope; where it
				// didn't (*nolmblock), about 0, retail being lit on both sides...
				if( asArgs.Contains( "-occluders" ) ) {
					Gain( d1 );
					var Tally = new Dictionary<int, double[]>();		// (pairs, sum dm, sum do (luminance), sum dm^2)
					// (a transparency mask that keeps a little of the ray, as most do by pasm's corner-texel rule, shades
					// like a solid surface: it counts as the blocker here, though Blocker would look past it)...
					bool bNoMasks = LmBvh.NoMasks;
					LmBvh.NoMasks = true;
					for( int k = 0; k < nPairs; k++ ) {
						int a = PA[k], b = PB[k];
						if( Math.Abs( M[a] - M[b] ) < 0.2 ) continue;
						// (a channel saturated or on the floor on either side can't show the step)
						if( !(Use[0][a] && Use[0][b] && Use[1][a] && Use[1][b] && Use[2][a] && Use[2][b]) ) continue;
						int iShade = M[a] < M[b] ? a : b, iLit = iShade == a ? b : a;
						LmSample s = S.Samples[iShade];
						int g = S.Bvh.Blocker( s.X, s.Y, s.Z, -d1[0] * 1e8, -d1[1] * 1e8, -d1[2] * 1e8, 0.5 / 1e8, 1.0, s.Plane, -1, S.TriOf( s ) );
						if( g < 0 ) continue;
						double dm = Mf[iLit] - Mf[iShade];
						double dO = 0.3 * (Obs[0][iLit] - Obs[0][iShade]) + 0.59 * (Obs[1][iLit] - Obs[1][iShade]) + 0.11 * (Obs[2][iLit] - Obs[2][iShade]);
						double[] t;
						if( !Tally.TryGetValue( g, out t ) ) Tally[g] = t = new double[4];
						t[0]++; t[1] += dm; t[2] += dO; t[3] += dm * dm;
					}
					LmBvh.NoMasks = bNoMasks;
					double fAll = Tally.Values.Sum( t => t[2] ) / Math.Max( 1e-9, Tally.Values.Sum( t => t[1] ) );
					Console.WriteLine( string.Format( IC, "  occluders' shadow edges (retail's step / the model's; all of them {0:0.000}):", fAll ) );
					foreach( var kv in Tally.Where( kv => kv.Value[0] >= 20 ).OrderByDescending( kv => kv.Value[0] ).Take( 30 ) )
						Console.WriteLine( string.Format( IC, "    {0,-28} {1,6} edge pairs, slope {2:0.000}{3}", S.GroupNames[kv.Key], kv.Value[0], kv.Value[2] / kv.Value[1],
							S.Bvh.Off != null && S.Bvh.Off.Contains( kv.Key ) ? " (not blocking already)" : "" ) );
				}
				// -sweep: each occluder with a transparency mask (pasm's corner-texel rule makes most of them solid) taken
				// out of the bake in turn, and the gain at the direction found with it out: the ones that raise it didn't
				// block in the original (*nolmblock), which the -occluders tally and recovery can't see...
				if( asArgs.Contains( "-sweep" ) ) {
					HashSet<int> Masked = new HashSet<int>();
					for( int t = 0; t < S.Bvh.Count; t++ ) if( S.Bvh.MaskOf[t] >= 0 ) Masked.Add( S.Bvh.Grp[t] );
					HashSet<int> Off0 = S.Bvh.Off;
					double fBase = Gain( d1 );
					Console.WriteLine( string.Format( IC, "  occluders with masks, each not blocking (gain {0:0.000} with all blocking):", fBase ) );
					foreach( int g in Masked.OrderBy( g => S.GroupNames[g] ) ) {
						if( Off0 != null && Off0.Contains( g ) ) continue;
						S.Bvh.Off = new HashSet<int>( Off0 ?? new HashSet<int>() ) { g };
						double fG = Gain( d1 );
						Console.WriteLine( string.Format( IC, "    {0,-28} gain {1:0.000} ({2:+0.000;-0.000})", S.GroupNames[g], fG, fG - fBase ) );
					}
					S.Bvh.Off = Off0;
				}
				F0[5] = d1[0].ToString( "0.00000", IC ); F0[6] = d1[1].ToString( "0.00000", IC ); F0[7] = d1[2].ToString( "0.00000", IC );
				asLines[nLine] = string.Join( " ", F0 );
				File.WriteAllLines( asArgs[4], asLines );
			}
			return 0;
		}
	}
}
