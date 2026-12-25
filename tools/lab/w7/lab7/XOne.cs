using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XOne {
		// (each item standing in a..b put at each place c..d: which leave every list and chart right)
		public static void Run( List<LList> Ls, int a, int b, int c, int d, string sOut ) {
			var K = new Links( Ls ); Console.WriteLine( K.n + " items, " + (K.Close() ? "" : "CIRCLE") ); var X = new XFit( Ls, Ls.First( z => z.P.Count >= 12 ).Name, "" ); var O = Enumerable.Range( 0, K.n ).ToList(); Console.WriteLine( "  as it is " + X.Total( O, true, "now" ) ); int n = 0;
			for( int i = a; i <= b; i++ ) { var S = new List<int>(); for( int p = c; p <= d; p++ ) { var P = O.ToList(); P.RemoveAt( i ); P.Insert( p, i ); bool ok = true; for( int k = Math.Min( i, p ); k <= Math.Max( i, p ) && ok; k++ ) if( k != p && (p > i ? K.Is( K.Items[i], K.Items[P[k]] ) : K.Is( K.Items[P[k]], K.Items[i] )) ) ok = false; if( !ok ) continue; if( X.Total( P, false, "" ) == 0 ) { S.Add( p ); if( n++ == 0 ) File.WriteAllLines( sOut, P.Select( z => K.Items[z] + "\t0" ) ); } } if( S.Count > 0 ) Console.WriteLine( "  item " + K.Items[i] + ": " + string.Join( " ", S ) ); }
		}
	}
}
