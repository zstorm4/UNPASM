// Rev30Thr: mtxthr, what an animation's compressed orientation keys say about the .aid threshold it was compiled with...
//////////////////////////////////////////////////////////////////////////////////////
// pasm keeps frame k as an orientation key when the point on the arc from the last key to frame k + 1, at k's time,
// compresses to other values than the last key and sqrt( their integer dot product ) <= cos( threshold ) * 16384.
// Where frames k and k + 1 both hold a key, both operands are known to within their compression steps, so each such
// pair gives a lower limit for cos( threshold ).  Where frame k holds no key and k + 1 does, the same product gives
// an upper limit, if frame k was in the source at all (the exporter left frames out).  Only tests over a short arc
// are read (pasm's slerp is a plain lerp there).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/17/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class Rev30Thr {
		static readonly System.Globalization.CultureInfo _Inv = System.Globalization.CultureInfo.InvariantCulture;

		// mtxthr <mst> [names] [-v] [-gaps <saved lines>]
		public static int Run( string[] asArgs ) {
			bool bVerbose = asArgs.Contains( "-v" ), bAll = asArgs.Contains( "-wide" );		// (-wide: the tests over wide arcs too, with their wide margin)
			int iGaps = Array.IndexOf( asArgs, "-gaps" ); string sGaps = iGaps > 0 ? asArgs[iGaps + 1] : null;
			List<string> Names = asArgs.Skip( 2 ).Where( (s, i) => !s.StartsWith( "-" ) && i + 2 != iGaps + 1 ).ToList();
			// (-gaps <saved lines>: each animation at the threshold its line has)
			var Thr = new Dictionary<string, float>(); int nAllBefore = 0, nAllGap = 0, nAnimsGap = 0, nAnims = 0;
			if( sGaps != null ) foreach( string l in File.ReadAllLines( sGaps ) ) { string[] a = l.Split( ' ' ); float t; if( a.Length >= 3 && float.TryParse( a[2], System.Globalization.NumberStyles.Float, _Inv, out t ) ) Thr[a[0]] = t; }
			PasmMath.Intel = true;
			float[] afThr = { -1.0f, 0.0f, 0.25f, 0.5f, 0.75f, 1.0f, 1.25f, 1.5f, 1.75f, 2.0f, 2.5f, 3.0f, 4.0f, 5.0f, 7.5f, 10.0f, 15.0f, 20.0f, 30.0f, 45.0f };
			using( Mst Master = new Mst( asArgs[1] ) ) {
				foreach( MstEntry E in Master.Entries.Where( e => e.Ext == "mtx" && (Names.Count == 0 || Names.Any( n => string.Equals( n, e.Base, StringComparison.OrdinalIgnoreCase ) )) ).OrderBy( e => e.Name, StringComparer.OrdinalIgnoreCase ) ) {
					XbAnim A = XbAnim.Read( Master.Read( E ) );
					if( !A.CompO ) { Console.WriteLine( "{0}: uncompressed orientations (the threshold plays no part)", E.Base ); continue; }
					List<float> grid = Rev30.Grid( A.TotalSecs );
					// each test: the product, how far the compression steps can move it, and whether the frame held a key
					var Tests = new List<Tuple<double, double, bool, string>>();
					int nBefore = 0, nGapSure = 0; double dGapLim = 0;
					if( sGaps != null ) {
						float fT; if( !Thr.TryGetValue( E.Base.ToLowerInvariant(), out fT ) ) continue;
						double fTolG = PasmAnim.Tolerance( new PasmAnimOptions { Threshold = fT } ); dGapLim = fTolG * 16384.0; dGapLim *= dGapLim;
					}
					foreach( XbAnimBone X in A.Bones ) {
						int n = X.O.Unit.Length;
						int[] f = new int[n];
						bool bOff = false;
						for( int i = 0; i < n; i++ ) { f[i] = i == n - 1 ? grid.Count - 1 : grid.FindIndex( t => PasmAnim.Unit( t, A.TotalSecs, A.TimeBits, false ) == X.O.Unit[i] ); if( f[i] < 0 ) bOff = true; }
						if( bOff ) continue;
						Func<int, float[]> Q = i => X.O.Fixed[i].Select( v => XbAnim.FixedCenter( v, 16384.0f ) ).ToArray();
						for( int i = 0; i + 1 < n; i++ ) {
							// key i + 1 at frame b; the frame before it, k: a key (i, with the key before it as the last), or none (i as the last)
							int b = f[i + 1], k = b - 1;
							if( k <= 0 ) continue;
							bool bKey = f[i] == k;
							int L = bKey ? i - 1 : i;
							if( L < 0 ) continue;
							float[] qL = Q( L ), qN = Q( i + 1 );
							if( PasmMath.Dot( qN, qL ) < 0.0 ) qN = qN.Select( v => -v ).ToArray();
							// (only where pasm's slerp is its plain lerp: on a wider arc its 1 / sin is rsqrtss's 12 bits, and the
							// point's length, so the product, moves by more than a threshold step with the last bits of the operands)
							double dCos = PasmMath.Dot( qL, qN );
							bool bWide = 1.0 - dCos * dCos > 0.00008;
							if( bWide && !bAll && sGaps == null ) continue;
							float s = (float)(((double)grid[k] - grid[f[L]]) / ((double)grid[b] - grid[f[L]]));
							float[] p = PasmMath.SlerpA( s, qL, qN );
							int[] P = p.Select( v => (int)Rev30.CompO( v ) ).ToArray();
							int[] KL = X.O.Fixed[L];
							if( P.SequenceEqual( KL ) ) continue;		// (same values: no key whatever the threshold; says nothing)
							double d = 0, e = 0;
							for( int c = 0; c < 4; c++ ) { d += (double)KL[c] * P[c]; e += Math.Abs( KL[c] ); }
							if( bWide ) e += 110000.0;
							// -gaps: a frame without a key, before a key that is not the last, that would surely have fired: it was not in
							// the source, and no copy of the last written frame stood there either (the exporter's rule puts one)...
							if( sGaps != null ) {
								if( !bKey && i + 1 < n - 1 ) { nBefore++; if( d + e <= dGapLim ) { nGapSure++; if( bVerbose ) Console.WriteLine( "   {0} {1} frame {2}: last key at {3}, product {4} +-{5}", E.Base, X.Name, k, f[L], d, e ); } }
								continue;
							}
							Tests.Add( Tuple.Create( d, e, bKey, X.Name + " frame " + k ) );
						}
					}
					if( sGaps != null ) { nAllBefore += nBefore; nAllGap += nGapSure; if( nGapSure > 0 ) nAnimsGap++; nAnims++; if( nGapSure > 0 ) Console.WriteLine( "{0}: {1} of {2} frames before a key were surely not in the source", E.Base, nGapSure, nBefore ); continue; }
					if( Tests.Count == 0 ) { Console.WriteLine( "{0}: no test to read", E.Base ); continue; }
					// cos( threshold ) >= sqrt( d ) / 16384 for every key test...
					var Keys = Tests.Where( t => t.Item3 ).ToList(); var Non = Tests.Where( t => !t.Item3 ).ToList();
					Func<double, double> Deg = d => d >= 268435456.0 ? 0.0 : Math.Acos( Math.Sqrt( d ) / 16384.0 ) * 180.0 / Math.PI;
					double dKeyMax = Keys.Count > 0 ? Keys.Max( t => t.Item1 ) : 0, dKeySure = Keys.Count > 0 ? Keys.Max( t => t.Item1 - t.Item2 ) : 0;
					var sb = new System.Text.StringBuilder();
					sb.AppendFormat( _Inv, "{0}: {1} key tests, {2} no-key tests; threshold at most {3:F2} (surely at most {4:F2});", E.Base, Keys.Count, Non.Count, Deg( dKeyMax ), Deg( dKeySure ) );
					foreach( float t in afThr ) {
						double fTol = PasmAnim.Tolerance( new PasmAnimOptions { Threshold = t } );
						double dLim = fTol * 16384.0; dLim *= dLim;
						// a key test that cannot fire at this threshold; a no-key frame that would fire (so it was left out)
						int nBadKey = Keys.Count( x => x.Item1 - x.Item2 > dLim ), nMaybeKey = Keys.Count( x => x.Item1 > dLim ) - nBadKey;
						int nOut = Non.Count( x => x.Item1 + x.Item2 <= dLim ), nMaybeOut = Non.Count( x => x.Item1 <= dLim ) - nOut;
						sb.AppendFormat( _Inv, " {0}:{1}+{2}/{3}+{4}", t, nBadKey, nMaybeKey, nOut, nMaybeOut );
					}
					Console.WriteLine( sb );
					if( bVerbose ) {
						foreach( var x in Keys.OrderByDescending( x => x.Item1 ).Take( 6 ) ) Console.WriteLine( "   key    {0}: product {1} +-{2} -> threshold <= {3:F3}", x.Item4, x.Item1, x.Item2, Deg( x.Item1 ) );
						foreach( var x in Non.OrderBy( x => x.Item1 ).Take( 6 ) ) Console.WriteLine( "   no key {0}: product {1} +-{2} -> threshold > {3:F3} or the frame left out", x.Item4, x.Item1, x.Item2, Deg( x.Item1 ) );
					}
				}
			}
			if( sGaps != null ) { Console.WriteLine( "{0} animations: {1} of {2} frames without a key before a key (not the last) were surely not in the source; {3} animations have one", nAnims, nAllGap, nAllBefore, nAnimsGap ); return 0; }
			Console.WriteLine( "(per threshold: key tests that surely cannot fire + maybe / frames without a key surely left out + maybe)" );
			return 0;
		}
	}
}
