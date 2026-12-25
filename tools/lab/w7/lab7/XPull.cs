using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XPull {
		// (all that need not stand after item b before item a, but the <spare> latest; the rest as it was)
		public static void Run( List<LList> Ls, string sOrd, int a, int b, int spare, string sOut ) {
			var K = new Links( Ls ); if( !K.Close() ) Console.WriteLine( "CIRCLE" ); var L5 = new HashSet<int>( Ls.First( z => z.Name == "5.24.0" ).Item ); var O = File.ReadAllLines( sOrd ).Select( z => int.Parse( z.Split( '\t' )[0] ) ).ToList(); var D = new Dictionary<int,double>(); for( int i = 0; i < O.Count; i++ ) D[O[i]] = i; O = K.Topo( null, D );
			Func<int,bool> Aft = x => x == a || x == b || K.Is( a, x ) || K.Is( b, x ); var Pre = O.Where( x => !Aft( x ) ).ToList(); int ia = O.IndexOf( a );
			// (of the ones that stood later, those of other lists alone stay)
			var Keep = new HashSet<int>( Pre.Where( x => O.IndexOf( x ) > ia && !L5.Contains( x ) ) ); foreach( int x in Pre.Where( x => L5.Contains( x ) && O.IndexOf( x ) > ia ) ) Keep.RemoveWhere( y => K.Is( y, x ) );
			var Mv = Pre.Where( x => O.IndexOf( x ) > ia && !Keep.Contains( x ) ).ToList(); foreach( int x in Mv.AsEnumerable().Reverse().Take( spare ).ToList() ) Mv.Remove( x ); var S = new HashSet<int>( Mv ); Console.WriteLine( Mv.Count + " items brought before " + a + ": " + string.Join( " ", Mv ) );
			var R = O.Take( ia ).Concat( Mv ).Concat( O.Skip( ia ).Where( x => !S.Contains( x ) ) ).ToList(); for( int i = 0; i < R.Count; i++ ) D[R[i]] = i; File.WriteAllLines( sOut, K.Topo( null, D ).Select( z => z + "\t0" ) );
		}
	}
}
