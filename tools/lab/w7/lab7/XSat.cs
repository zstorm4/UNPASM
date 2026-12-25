using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XSat {
		// (which triangle of each doubled pair is copy one's: no link from copy two to copy one, and the copies in one inner order: two-satisfiability)
		public static void Run( List<LList> Ls, string sFile, string sOut, bool bOrder ) {
			var K = new Links( Ls ); K.Close(); var Out = new List<string>(); int g9 = 0;
			foreach( var g in XTwo.Read( sFile ) ) {
				int n = g.Count; var Imp = new List<int>[2 * n]; for( int i = 0; i < 2 * n; i++ ) Imp[i] = new List<int>(); int c1 = 0, c2 = 0;		// (literal 2i: copy one is x[0]; 2i+1: it is x[1])
				Action<int, int> Not = ( a, b ) => { Imp[a].Add( b ^ 1 ); Imp[b].Add( a ^ 1 ); };		// (not both)
				for( int i = 0; i < n; i++ ) for( int j = 0; j < n; j++ ) for( int p = 0; p < 2; p++ ) for( int q = 0; q < 2; q++ ) {
					if( i == j && p == q ) continue; if( K.Is( g[i][p], g[j][q] ) ) { int a = 2 * i + (1 - p), b = 2 * j + q; if( i == j ) { Imp[a].Add( a ^ 1 ); c1++; } else { Not( a, b ); c1++; } }		// (p in copy two, q in copy one)
					if( bOrder && i < j && K.Is( g[i][p], g[j][q] ) && K.Is( g[j][1 - q], g[i][1 - p] ) ) { c2++; Not( 2 * i + p, 2 * j + q ); Not( 2 * i + (1 - p), 2 * j + (1 - q) ); }
				}
				// (Tarjan)
				int N = 2 * n, t = 0, nc = 0; var Ix = Enumerable.Repeat( -1, N ).ToArray(); var Lo = new int[N]; var Co = Enumerable.Repeat( -1, N ).ToArray(); var St = new Stack<int>(); var On = new bool[N];
				Action<int> Go = null; Go = v => { Ix[v] = Lo[v] = t++; St.Push( v ); On[v] = true; foreach( int u in Imp[v] ) { if( Ix[u] < 0 ) { Go( u ); Lo[v] = Math.Min( Lo[v], Lo[u] ); } else if( On[u] ) Lo[v] = Math.Min( Lo[v], Ix[u] ); } if( Lo[v] == Ix[v] ) { int u; do { u = St.Pop(); On[u] = false; Co[u] = nc; } while( u != v ); nc++; } };
				for( int v = 0; v < N; v++ ) if( Ix[v] < 0 ) Go( v );
				var Bad = Enumerable.Range( 0, n ).Where( i => Co[2 * i] == Co[2 * i + 1] ).ToList(); int sw = 0; var Val = new bool[n]; for( int i = 0; i < n; i++ ) { Val[i] = Co[2 * i] < Co[2 * i + 1]; if( !Val[i] ) sw++; }
				Console.WriteLine( "  object {0}: {1} pairs, {2} + {3} rules; {4}; {5} pairs the other way round than by number", g9++, n, c1, c2, Bad.Count == 0 ? "can be" : "CANNOT BE: " + Bad.Count + " pairs: " + string.Join( " ", Bad.Take( 20 ).Select( i => g[i][0] + "/" + g[i][1] ) ), sw );
				foreach( var i in Enumerable.Range( 0, n ) ) Out.Add( Val[i] ? g[i][0] + " " + g[i][1] : g[i][1] + " " + g[i][0] ); Out.Add( "" );
			}
			File.WriteAllLines( sOut, Out );
		}
	}
}
