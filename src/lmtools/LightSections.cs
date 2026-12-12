//////////////////////////////////////////////////////////////////////////////////////
// LightSections.cs - where a rebuilt world's lightmaps miss retail's, section by section.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// The world's lightmapped texels (LmScene's samples, retail's values) are put in cubes of
// -cell units (default 32) and the rebuild read at each (as lmcompare / lmrefine do). Per
// cube: texels, the squared error it holds (its share of the world's), RMS, the mean
// difference per channel (rebuild - retail), both means, the share of retail's texels
// near black and near white, and the up-facing share (floors) - and, with -lights, the
// fitted lights within -near units of it (type, position, colour x intensity, radius).
// Sorted by squared error: the sections to look at first.
//
// lmsections <retail mst> <rebuilt mst> <retail world> <rebuilt world> [-cell n] [-top n]
//   [-lights <lmfit file>] [-near n] [-samples n] [-region x0 z0 x1 z1] [-csv <file>]
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/14/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class LightSections {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		class Cell {
			public int N, Dark, Bright, Up;
			public double[] Sq = new double[3], D = new double[3], Ret = new double[3], Reb = new double[3];
			public double X0 = double.MaxValue, Y0 = double.MaxValue, Z0 = double.MaxValue, X1 = double.MinValue, Y1 = double.MinValue, Z1 = double.MinValue;
		}

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			double fCell = Opt( "-cell" ) != null ? double.Parse( Opt( "-cell" ), IC ) : 32;
			double fNear = Opt( "-near" ) != null ? double.Parse( Opt( "-near" ), IC ) : 24;
			int nTop = Opt( "-top" ) != null ? int.Parse( Opt( "-top" ) ) : 25;
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 600000;
			double[] Reg = null;
			int nReg = Array.IndexOf( asArgs, "-region" );
			if( nReg > 0 ) Reg = Enumerable.Range( 1, 4 ).Select( k => double.Parse( asArgs[nReg + k], IC ) ).ToArray();
			string sWorldR = asArgs[3], sWorldB = asArgs[4];
			using( Mst R = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				XbWorld wr = XbWorld.Read( R.Read( R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, sWorldR, StringComparison.OrdinalIgnoreCase ) ) ) );
				XbWorld wb = XbWorld.Read( B.Read( B.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, sWorldB, StringComparison.OrdinalIgnoreCase ) ) ) );
				LmScene S = LmScene.Build( R, wr, new List<Tuple<string, Mtx43>>(), nSamples );
				var Lit = LightRefine.Lit( B, wb );
				var Cells = new Dictionary<string, Cell>();
				double[] SqAll = new double[3];
				int nAll = 0;
				foreach( LmSample s in S.Samples ) {
					if( Reg != null && (s.X < Reg[0] || s.Z < Reg[1] || s.X > Reg[2] || s.Z > Reg[3]) ) continue;
					Tuple<XbTex, double[]> t;
					if( !Lit.TryGetValue( s.TriKey, out t ) ) continue;
					double[] uv = t.Item2, w = s.Bary;
					double[] c = LightRefine.Sample( t.Item1, w[0] * uv[0] + w[1] * uv[2] + w[2] * uv[4], w[0] * uv[1] + w[1] * uv[3] + w[2] * uv[5] );
					int[] o = { s.R, s.G, s.B };
					string sKey = string.Format( IC, "{0},{1},{2}", (int)Math.Floor( s.X / fCell ), (int)Math.Floor( s.Y / fCell ), (int)Math.Floor( s.Z / fCell ) );
					Cell C;
					if( !Cells.TryGetValue( sKey, out C ) ) Cells[sKey] = C = new Cell();
					C.N++; nAll++;
					for( int ch = 0; ch < 3; ch++ ) {
						double d = c[ch] - o[ch];
						C.Sq[ch] += d * d; C.D[ch] += d; C.Ret[ch] += o[ch]; C.Reb[ch] += c[ch];
						SqAll[ch] += d * d;
					}
					if( o.Max() <= 8 ) C.Dark++;
					if( o.Max() >= 240 ) C.Bright++;
					if( s.NY > 0.7 ) C.Up++;
					C.X0 = Math.Min( C.X0, s.X ); C.Y0 = Math.Min( C.Y0, s.Y ); C.Z0 = Math.Min( C.Z0, s.Z );
					C.X1 = Math.Max( C.X1, s.X ); C.Y1 = Math.Max( C.Y1, s.Y ); C.Z1 = Math.Max( C.Z1, s.Z );
				}
				List<LmFitLight> Lights = null;
				if( Opt( "-lights" ) != null ) {
					int[] Floor; double[] SkyH, SkyZ;
					Lights = LightRefine.Read( Opt( "-lights" ), out Floor, out SkyH, out SkyZ );
				}
				double fTot = SqAll.Sum();
				Console.WriteLine( string.Format( IC, "{0} -> {1}: {2} texels in {3} cells of {4} units; RMS {5:0.0}/{6:0.0}/{7:0.0}", sWorldR, sWorldB, nAll, Cells.Count, fCell,
					Math.Sqrt( SqAll[0] / nAll ), Math.Sqrt( SqAll[1] / nAll ), Math.Sqrt( SqAll[2] / nAll ) ) );
				StreamWriter Csv = Opt( "-csv" ) != null ? new StreamWriter( Opt( "-csv" ) ) : null;
				if( Csv != null ) Csv.WriteLine( "x0,y0,z0,x1,y1,z1,texels,share,rms,dr,dg,db,retr,retg,retb,rebr,rebg,rebb,dark,bright,up" );
				int nRank = 0;
				foreach( var kv in Cells.OrderByDescending( k => k.Value.Sq.Sum() ) ) {
					Cell C = kv.Value;
					double n = C.N;
					if( Csv != null ) Csv.WriteLine( string.Format( IC, "{0:0.#},{1:0.#},{2:0.#},{3:0.#},{4:0.#},{5:0.#},{6},{7:0.0000},{8:0.0},{9:0.0},{10:0.0},{11:0.0},{12:0.0},{13:0.0},{14:0.0},{15:0.0},{16:0.0},{17:0.0},{18:0.00},{19:0.00},{20:0.00}",
						C.X0, C.Y0, C.Z0, C.X1, C.Y1, C.Z1, C.N, C.Sq.Sum() / fTot, Math.Sqrt( C.Sq.Sum() / 3 / n ), C.D[0] / n, C.D[1] / n, C.D[2] / n, C.Ret[0] / n, C.Ret[1] / n, C.Ret[2] / n, C.Reb[0] / n, C.Reb[1] / n, C.Reb[2] / n, C.Dark / n, C.Bright / n, C.Up / n ) );
					if( ++nRank > nTop ) continue;
					Console.WriteLine( string.Format( IC, "#{0,-3} x {1:0}..{2:0} y {3:0}..{4:0} z {5:0}..{6:0}: {7} texels ({8:0}% up), {9:0.0}% of the error, RMS {10:0.0}; rebuild - retail {11:+0;-0}/{12:+0;-0}/{13:+0;-0}; retail {14:0}/{15:0}/{16:0} ours {17:0}/{18:0}/{19:0}; near black {20:0}%, near white {21:0}%",
						nRank, C.X0, C.X1, C.Y0, C.Y1, C.Z0, C.Z1, C.N, 100 * C.Up / n, 100 * C.Sq.Sum() / fTot, Math.Sqrt( C.Sq.Sum() / 3 / n ),
						C.D[0] / n, C.D[1] / n, C.D[2] / n, C.Ret[0] / n, C.Ret[1] / n, C.Ret[2] / n, C.Reb[0] / n, C.Reb[1] / n, C.Reb[2] / n, 100 * C.Dark / n, 100 * C.Bright / n ) );
					if( Lights == null ) continue;
					foreach( LmFitLight L in Lights ) {
						if( L.Type == 2 ) continue;
						double dx = Math.Max( 0, Math.Max( C.X0 - L.X, L.X - C.X1 ) ), dy = Math.Max( 0, Math.Max( C.Y0 - L.Y, L.Y - C.Y1 ) ), dz = Math.Max( 0, Math.Max( C.Z0 - L.Z, L.Z - C.Z1 ) );
						if( dx * dx + dy * dy + dz * dz > fNear * fNear ) continue;
						Console.WriteLine( string.Format( IC, "       {0} at ({1:0.#}, {2:0.#}, {3:0.#}) amp {4:0.0}/{5:0.0}/{6:0.0} r {7:0.#}{8}", L.Type == 0 ? "spot" : "omni", L.X, L.Y, L.Z, L.A[0], L.A[1], L.A[2], L.R,
							L.Type == 0 ? string.Format( IC, " dir ({0:0.##}, {1:0.##}, {2:0.##}) cone {3:0}/{4:0} deg", L.DX, L.DY, L.DZ, L.Inner * 180 / Math.PI, L.Outer * 180 / Math.PI ) : "" ) );
					}
				}
				if( Csv != null ) Csv.Close();
			}
			return 0;
		}
	}
}
