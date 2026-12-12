//////////////////////////////////////////////////////////////////////////////////////
// LightLampScan.cs -
//
// Author: unpasm
//////////////////////////////////////////////////////////////////////////////////////
// lmlampscan <retail mst> <rebuilt mst> <retail world> <rebuilt world> -box x0 y0 z0 x1 y1 z1 -grid x0 y0 z0 x1 y1 z1 <step>
//            [-samples n] [-source <wld>] [-ny f] [-top n]
//   Where one more omni would close the gap between retail and pasm's bake of the rebuilt world, over the texels in -box
//   (only those facing up by -ny or more, default -1 = all): every grid point is tried as a lamp with shadows (the model's
//   ray test), its strength fitted to retail minus pasm (green, 0-1) by least squares, and the points ranked two ways:
//   "level" (the lamp alone: how much of the squared gap it removes) and "pattern" (the lamp plus a constant: how well its
//   light and shadows follow the gap's shape). Strength is 2.85 x radius x intensity (omni). For a faint lamp casting the
//   shadows on we01's lower floor (the user, 11/24)...
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who     Description
// -------- ------- --------------------------------------------------------------------
// 11/24/26 unpasm  Created.
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Unpasm {

	static class LightLampScan {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			Func<string, int, double[]> Nums = ( k, n ) => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + n < asArgs.Length ? Enumerable.Range( 1, n ).Select( j => double.Parse( asArgs[i + j], IC ) ).ToArray() : null; };
			double[] Box = Nums( "-box", 6 ), Grid = Nums( "-grid", 7 );
			if( Box == null || (Grid == null && Opt( "-dump" ) == null) ) { Console.WriteLine( "lmlampscan <retail mst> <rebuilt mst> <retail world> <rebuilt world> -box x0 y0 z0 x1 y1 z1 -grid x0 y0 z0 x1 y1 z1 <step> [-samples n] [-source <wld>] [-ny f] [-top n]" ); return 1; }
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 1000000;
			double fNy = Opt( "-ny" ) != null ? double.Parse( Opt( "-ny" ), IC ) : -1;
			int nTop = Opt( "-top" ) != null ? int.Parse( Opt( "-top" ) ) : 12;
			using( Mst R = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				XbWorld wr = XbWorld.Read( R.Read( R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[3], StringComparison.OrdinalIgnoreCase ) ) ) );
				XbWorld wb = XbWorld.Read( B.Read( B.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[4], StringComparison.OrdinalIgnoreCase ) ) ) );
				var Objects = wr.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
				LmScene S = LmScene.Build( R, wr, Objects, nSamples );
				if( Opt( "-source" ) != null ) S.Bvh.Off = LightBlock.SourceOff( S, wr, ApeFile.Read( File.ReadAllBytes( Opt( "-source" ) ) ) );
				// the texels in the box, with retail minus pasm (green)...
				var Lit = LightRefine.Lit( B, wb );
				List<LmSample> Smp = new List<LmSample>();
				List<double> Gap = new List<double>();
				foreach( LmSample s in S.Samples ) {
					if( s.X < Box[0] || s.X > Box[3] || s.Y < Box[1] || s.Y > Box[4] || s.Z < Box[2] || s.Z > Box[5] || s.NY < fNy ) continue;
					Tuple<XbTex, double[]> t;
					if( !Lit.TryGetValue( s.TriKey, out t ) ) continue;
					double[] uv = t.Item2, w = s.Bary;
					double[] c = LightRefine.Sample( t.Item1, w[0] * uv[0] + w[1] * uv[2] + w[2] * uv[4], w[0] * uv[1] + w[1] * uv[3] + w[2] * uv[5] );
					Smp.Add( s ); Gap.Add( (s.G - c[1]) / 255.0 );
				}
				// (-dump <csv>: the box's texels with retail's and pasm's colours and the normal, then stop if there is no -grid; for
				// reading thin shadow bands at full density, 11/24)...
				if( Opt( "-dump" ) != null ) {
					using( StreamWriter sw = new StreamWriter( Opt( "-dump" ) ) ) {
						sw.WriteLine( "x,y,z,nx,ny,nz,rR,rG,rB,pR,pG,pB" );
						foreach( LmSample s in Smp ) {
							Tuple<XbTex, double[]> t = Lit[s.TriKey];
							double[] uv = t.Item2, w = s.Bary;
							double[] c = LightRefine.Sample( t.Item1, w[0] * uv[0] + w[1] * uv[2] + w[2] * uv[4], w[0] * uv[1] + w[1] * uv[3] + w[2] * uv[5] );
							sw.WriteLine( string.Format( IC, "{0:0.###},{1:0.###},{2:0.###},{3:0.###},{4:0.###},{5:0.###},{6},{7},{8},{9:0.#},{10:0.#},{11:0.#}", s.X, s.Y, s.Z, s.NX, s.NY, s.NZ, s.R, s.G, s.B, c[0], c[1], c[2] ) );
						}
					}
					Console.WriteLine( "{0} texels written to {1}", Smp.Count, Opt( "-dump" ) );
					if( Grid == null ) return 0;
				}
				// (-thin k: every k-th texel only; -highpass r: the gap and each lamp's light taken about their mean over the texels within
				// r units, so only crisp light and shadow counts, not the level; for the shadow bands on we01's lower floor, 11/24)...
				int nThin = Opt( "-thin" ) != null ? int.Parse( Opt( "-thin" ) ) : 1;
				if( nThin > 1 ) {
					Smp = Smp.Where( ( s, i ) => i % nThin == 0 ).ToList();
					Gap = Gap.Where( ( g, i ) => i % nThin == 0 ).ToList();
				}
				int N = Smp.Count;
				double fHigh = Opt( "-highpass" ) != null ? double.Parse( Opt( "-highpass" ), IC ) : 0;
				int[][] Near = null;
				if( fHigh > 0 ) {
					var Cell = new Dictionary<long, List<int>>();
					Func<double, long> C = v => (long)Math.Floor( v / fHigh );
					for( int i = 0; i < N; i++ ) {
						long k = (C( Smp[i].X ) * 100003 + C( Smp[i].Y )) * 100003 + C( Smp[i].Z );
						List<int> l; if( !Cell.TryGetValue( k, out l ) ) Cell[k] = l = new List<int>(); l.Add( i );
					}
					Near = new int[N][];
					for( int i = 0; i < N; i++ ) {
						List<int> l = new List<int>();
						long cx = C( Smp[i].X ), cy = C( Smp[i].Y ), cz = C( Smp[i].Z );
						for( long a = -1; a <= 1; a++ ) for( long b = -1; b <= 1; b++ ) for( long c = -1; c <= 1; c++ ) {
							List<int> m; if( !Cell.TryGetValue( ((cx + a) * 100003 + cy + b) * 100003 + cz + c, out m ) ) continue;
							foreach( int j in m ) {
								double dx = Smp[j].X - Smp[i].X, dy = Smp[j].Y - Smp[i].Y, dz = Smp[j].Z - Smp[i].Z;
								if( dx * dx + dy * dy + dz * dz <= fHigh * fHigh ) l.Add( j );
							}
						}
						Near[i] = l.ToArray();
					}
					List<double> Hp = new List<double>();
					for( int i = 0; i < N; i++ ) Hp.Add( Gap[i] - Near[i].Average( j => Gap[j] ) );
					Gap = Hp;
					Console.WriteLine( string.Format( IC, "high-pass over {0} units: {1:0.#} neighbours a texel", fHigh, Near.Average( a => a.Length ) ) );
				}
				double fMeanGap = Gap.Average(), fSS = Gap.Sum( g => g * g ), fSSc = Gap.Sum( g => (g - fMeanGap) * (g - fMeanGap) );
				Console.WriteLine( string.Format( IC, "{0} texels in the box; retail minus pasm: mean {1:+0.0;-0.0} levels, RMS {2:0.0}, RMS about the mean {3:0.0}", N, fMeanGap * 255, Math.Sqrt( fSS / N ) * 255, Math.Sqrt( fSSc / N ) * 255 ) );
				// the grid...
				List<double[]> Pts = new List<double[]>();
				for( double x = Grid[0]; x <= Grid[3] + 1e-9; x += Grid[6] )
					for( double y = Grid[1]; y <= Grid[4] + 1e-9; y += Grid[6] )
						for( double z = Grid[2]; z <= Grid[5] + 1e-9; z += Grid[6] ) Pts.Add( new[] { x, y, z } );
				double[][] Res = new double[Pts.Count][];
				Parallel.For( 0, Pts.Count, k => {
					double px = Pts[k][0], py = Pts[k][1], pz = Pts[k][2];
					double[] b = new double[N];
					int nLit = 0;
					for( int i = 0; i < N; i++ ) {
						LmSample s = Smp[i];
						double vx = px - s.X, vy = py - s.Y, vz = pz - s.Z, r = Math.Sqrt( vx * vx + vy * vy + vz * vz );
						if( r < 0.5 ) continue;
						double c = (vx * s.NX + vy * s.NY + vz * s.NZ) / r;
						if( c <= 0 ) continue;
						if( S.Through( s, vx, vy, vz, 0.001, 1.0 ) <= 0 ) continue;
						b[i] = c / (Math.PI * r * r); nLit++;
					}
					if( Near != null ) {
						double[] h = new double[N];
						for( int i = 0; i < N; i++ ) { double m = 0; foreach( int j in Near[i] ) m += b[j]; h[i] = b[i] - m / Near[i].Length; }
						b = h;
					}
					double bd = 0, bb = 0, mb = b.Average();
					for( int i = 0; i < N; i++ ) { bd += b[i] * Gap[i]; bb += b[i] * b[i]; }
					double a = bb > 0 ? (Near != null ? bd / bb : Math.Max( 0, bd / bb )) : 0, fLevel = a * bd;
					double bdc = 0, bbc = 0;
					for( int i = 0; i < N; i++ ) { bdc += (b[i] - mb) * (Gap[i] - fMeanGap); bbc += (b[i] - mb) * (b[i] - mb); }
					double a2 = bbc > 0 ? Math.Max( 0, bdc / bbc ) : 0, fPattern = a2 * bdc;
					Res[k] = new[] { px, py, pz, a, fLevel, a2, fPattern, nLit };
				} );
				foreach( var how in new[] { Tuple.Create( "level", 4, 3 ), Tuple.Create( "pattern", 6, 5 ) } ) {
					Console.WriteLine( "best by {0} ({1}):", how.Item1, how.Item1 == "level" ? "share of the squared gap the lamp alone removes" : "share of the gap's shape about its mean the lamp's light and shadows follow" );
					foreach( double[] r in Res.Where( r => r[how.Item2] > 0 ).OrderByDescending( r => r[how.Item2] ).Take( nTop ) )
						Console.WriteLine( string.Format( IC, "  ({0:0.#}, {1:0.#}, {2:0.#}) removes {3:0.0}% strength {4:0.#} (radius 100: intensity {5:0.###}), lights {6} of {7}",
							r[0], r[1], r[2], 100 * r[how.Item2] / (how.Item1 == "level" ? fSS : fSSc), r[how.Item3], r[how.Item3] / 285.0, (int)r[7], N ) );
				}
			}
			return 0;
		}
	}
}
