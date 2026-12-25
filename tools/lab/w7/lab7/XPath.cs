using System; using System.Collections.Generic; using System.Linq;
namespace Unpasm {
	static class XPath {
		// (why must a stand before b: the shortest chain of links)
		public static void Run( List<LList> Ls, int a, int b ) {
			var K = new Links( Ls ); var P = new Dictionary<int,int>(); var Q = new Queue<int>(); Q.Enqueue( a ); P[a] = -1; while( Q.Count > 0 && !P.ContainsKey( b ) ) { int x = Q.Dequeue(); foreach( int y in K.After[x] ) if( !P.ContainsKey( y ) ) { P[y] = x; Q.Enqueue( y ); } }
			if( !P.ContainsKey( b ) ) { Console.WriteLine( a + " need not stand before " + b ); return; } var S = new List<string>(); for( int x = b; P[x] >= 0; x = P[x] ) S.Insert( 0, P[x] + " -> " + x + " (" + K.Why[Tuple.Create( P[x], x )] + ")" ); Console.WriteLine( string.Join( "; ", S ) );
		}
	}
}
