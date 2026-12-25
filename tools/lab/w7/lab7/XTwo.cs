using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
namespace Unpasm {
	static class XTwo {
		public static List<List<int[]>> Read( string sFile ) { return File.ReadAllText( sFile ).Replace( "\r", "" ).Split( new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries ).Select( g => g.Split( '\n' ).Where( z => z != "" ).Select( z => z.Split( ' ' ).Select( int.Parse ).ToArray() ).ToList() ).ToList(); }
		// (a doubled object's copies: one whole, then the other, in one inner order: the links that makes, carried from copy to copy; then an order near the one now)
		public static void Run( List<LList> Ls, string sFile, string sOut, string sLinks ) {
			var K = new Links( Ls ); var G = Read( sFile ); K.Close(); int n0 = K.Why.Count, nRound = 0; foreach( var g in G ) { int both = 0, k0 = 0, k1 = 0; var W9 = new Dictionary<int,int>(); foreach( var x in g ) foreach( var y in g ) if( x != y ) { bool a = K.Is( x[0], y[0] ), b = K.Is( y[1], x[1] ); if( a ) k0++; if( K.Is( x[1], y[1] ) ) k1++; if( a && b ) { both++; foreach( var z in new[] { x[0], y[0] } ) { int c; W9.TryGetValue( z, out c ); W9[z] = c + 1; } } } Console.WriteLine( "    object of " + g.Count + ": copy one tells " + k0 + ", copy two " + k1 + ", against each other " + both + "  by triangle " + string.Join( " ", W9.OrderByDescending( z => z.Value ).Take( 25 ).Select( z => z.Key + ":" + z.Value ) ) ); } var Add = new List<string>(); Action<int, int> L = ( a, b ) => { if( a != b && !K.After[a].Contains( b ) ) { K.Link( a, b, "two" ); Add.Add( a + "-" + b ); } };
			// (which of a pair on the same vertices is copy one cannot be told: the first in the order now)
			foreach( var g in G ) foreach( var x in g ) foreach( var y in g ) if( x != y ) L( x[0], y[1] ); foreach( var g in G ) foreach( var x in g ) L( x[0], x[1] );
						for( ;; ) {
				if( !K.Close() ) { Console.WriteLine( "  CIRCLE in round " + nRound ); return; } int n = K.Why.Count; foreach( var g in G ) foreach( var x in g ) foreach( var y in g ) if( x != y ) { if( K.Is( x[0], y[0] ) ) L( x[1], y[1] ); if( K.Is( x[1], y[1] ) ) L( x[0], y[0] ); } nRound++; if( K.Why.Count == n ) break;
			}
			Console.WriteLine( "  " + n0 + " links, " + (K.Why.Count - n0) + " more by the copies, " + nRound + " rounds, no circle" );
			foreach( var g in G ) { long k = 0; foreach( var x in g ) foreach( var y in g ) if( x != y && K.Is( x[0], y[0] ) ) k++; Console.WriteLine( "    object of " + g.Count + ": " + k + " of " + g.Count * (g.Count - 1) / 2 + " pairs known" ); }
			var D = K.Items.ToDictionary( z => z, z => (double)z ); foreach( var g in G ) { double top = g.Max( x => D[x[0]] ); var O1 = g.OrderBy( x => D[x[0]] ).ToList(); for( int k = 0; k < O1.Count; k++ ) D[O1[k][1]] = top + (k + 1) * .001; }
			var O = K.Topo( null, D ); foreach( var g in G ) { var At = O.Select( ( z, k ) => new { z, k } ).ToDictionary( z => z.z, z => z.k ); var A = g.OrderBy( x => At[x[0]] ).ToList(); long d = 0; for( int i = 0; i < A.Count; i++ ) for( int j = i + 1; j < A.Count; j++ ) if( At[A[i][1]] > At[A[j][1]] ) d++; Console.WriteLine( "    copies at " + g.Min( x => At[x[0]] ) + "-" + g.Max( x => At[x[0]] ) + " and " + g.Min( x => At[x[1]] ) + "-" + g.Max( x => At[x[1]] ) + ", inner order apart in " + d + " pairs" ); }
			File.WriteAllLines( sOut, O.Select( z => z + "\t0" ) ); if( sLinks != "" ) File.WriteAllLines( sLinks, Add );
		}
	}
}
