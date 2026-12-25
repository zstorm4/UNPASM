using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XHas {
		// (every experiment met that takes list face q and no face of Not: how often, and what kept it out)
		public static void Run( List<LList> Ls, string sList, int n, int seed, int q, int[] Not, bool bLinks ) {
			var K = new Links( Ls ); LList l = Ls.First( z => z.Name == sList ); var R = new Random( seed ); var T = new Tgt( l ); var H = new Dictionary<string,int>(); int nEnd = 0;
			Console.WriteLine( "  before L" + q + ": " + string.Join( " ", T.Before[q] ) ); foreach( int b in Not ) Console.WriteLine( "  before L" + b + ": " + string.Join( " ", T.Before[b] ) );
			for( int t = 0; t < n; t++ ) {
				var P = bLinks ? Links.Put( l, K.Topo( R, null ) ) : l.P.OrderBy( z => R.Next() ).ToList(); T.Init( P ); int nIn = 0;
				while( true ) {
					var F = new List<int>();
					for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) {
						int j; SExp x = T.Sim.BestExperiment( i, out j ); int r = T.Fits( x ); if( r > 0 ) F.Add( i );
						if( r >= 0 && x.F.Any( u => u == q ) && !x.F.Any( u => u != 0xffff && Not.Contains( u ) ) ) { var S = new List<string>(); int k0 = 0; foreach( int e in x.End ) { S.Add( string.Join( " ", x.F.Skip( k0 ).Take( e - k0 ).Select( u => u == 0xffff ? "-" : u + "" ) ) ); k0 = e; } string s = r + " val " + x.Val + ": " + string.Join( " | ", S ) + (r > 0 ? "" : "  (" + T.Why + ")"); int c; H.TryGetValue( s, out c ); H[s] = c + 1; }
					}
					if( F.Count == 0 ) break; int b = F[R.Next( F.Count )]; int jj; SExp w = T.Sim.BestExperiment( b, out jj ); T.Fits( w ); nIn += w.F.Count( u => u != 0xffff ); T.Commit( b, w );
				}
				if( nIn == T.N ) nEnd++;
			}
			Console.WriteLine( "  whole " + nEnd + " of " + n + "; " + H.Count + " experiments" ); foreach( var kv in H.OrderByDescending( z => z.Key[0] ).ThenByDescending( z => z.Value ).Take( 30 ) ) Console.WriteLine( "  " + kv.Value + "x " + kv.Key );
		}
	}
}
