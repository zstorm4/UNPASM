using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XRand {
		// (random orders, decoded by random choice of a fitting start: how far, and the experiments that take the list's first face)
		public static void Run( LList l, int n, int seed ) {
			var R = new Random( seed ); var T = new Tgt( l ); int nBest = 0; var L0 = new Dictionary<string,int>();
			for( int t = 0; t < n; t++ ) {
				var P = l.P.ToList(); for( int i = P.Count - 1; i > 0; i-- ) { int j = R.Next( i + 1 ); var x = P[i]; P[i] = P[j]; P[j] = x; }
				T.Init( P ); int nIn = 0, nR = 0; string s0 = null;
				while( true ) {
					var F = new List<int>(); for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) { int j; SExp x = T.Sim.BestExperiment( i, out j ); if( T.Fits( x ) > 0 ) F.Add( i ); }
					if( F.Count == 0 ) break; int b = F[R.Next( F.Count )]; int jj; SExp w = T.Sim.BestExperiment( b, out jj ); T.Fits( w );
					if( w.F.Any( u => u == 0 ) ) s0 = "val " + w.Val + ": " + string.Join( " ", w.F.Select( u => u == 0xffff ? "-" : u + "" ) ) + " ends " + string.Join( ",", w.End );
					nIn += w.F.Count( u => u != 0xffff ); nR++; T.Commit( b, w );
				}
				if( s0 != null ) { int c; L0.TryGetValue( s0, out c ); L0[s0] = c + 1; }
				if( nIn > nBest ) { nBest = nIn; Console.WriteLine( t + ": " + nR + " rounds, " + nIn + " of " + T.N ); }
			}
			foreach( var kv in L0.OrderByDescending( z => z.Value ).Take( 12 ) ) Console.WriteLine( "  L0 " + kv.Value + "x " + kv.Key );
		}
	}
}
