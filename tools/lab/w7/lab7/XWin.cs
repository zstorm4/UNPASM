using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XWin {
		// (how many of the list's faces must stand before and after an item: where it can be at all; and the links straight out of and into it)
		public static void Run( List<LList> Ls, string sList, int[] Its, string sOrd ) {
			var K = new Links( Ls ); K.Close(); LList l = Ls.First( z => z.Name == sList ); var W = l.Item.GroupBy( z => z ).ToDictionary( g => g.Key, g => g.Count() ); var O = File.ReadAllLines( sOrd ).Select( z => int.Parse( z.Split( '\t' )[0] ) ).Where( W.ContainsKey ).ToList(); int N = l.P.Count; var At = new Dictionary<int,int>(); int n = 0; foreach( int i in O ) { At[i] = n; n += W[i]; }
			foreach( int i in Its.Length > 0 ? Its : O.ToArray() ) {
				int b = W.Where( z => K.Is( z.Key, i ) ).Sum( z => z.Value ), a = W.Where( z => K.Is( i, z.Key ) ).Sum( z => z.Value ); Console.WriteLine( "item " + i + " at " + At[i] + " can be " + b + ".." + (N - a - W[i]) + "  " + string.Join( " ", l.P.Where( ( t, k ) => l.Item[k] == i ).Select( t => string.Join( ",", t ) ) ) );
				if( Its.Length > 0 ) { Console.WriteLine( "   into: " + string.Join( " ", K.After.Where( z => z.Value.Contains( i ) && !z.Value.Any( y => y != i && K.Is( y, i ) ) ).Select( z => z.Key + "@" + (At.ContainsKey( z.Key ) ? At[z.Key] : -1) + "(" + K.Why[Tuple.Create( z.Key, i )] + ")" ) ) ); Console.WriteLine( "   out: " + string.Join( " ", K.After[i].Where( z => !K.After[i].Any( y => y != z && K.Is( y, z ) ) ).Select( z => z + "@" + (At.ContainsKey( z ) ? At[z] : -1) + "(" + K.Why[Tuple.Create( i, z )] + ")" ) ) ); }
			}
		}
	}
}
