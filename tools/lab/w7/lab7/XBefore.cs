using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XBefore {
		// (item b, and all that must stand before it, right before item a; the rest as it was: several pairs b-a, one after another)
		public static void Run( List<LList> Ls, string sOrd, string sPairs, string sOut ) {
			var K = new Links( Ls ); if( !K.Close() ) Console.WriteLine( "CIRCLE" ); var O = sOrd == "-" ? K.Items.ToList() : File.ReadAllLines( sOrd ).Select( z => int.Parse( z.Split( '\t' )[0] ) ).ToList();
			foreach( string p in sPairs.Split( ',' ) ) { int b = int.Parse( p.Split( '-' )[0] ), a = int.Parse( p.Split( '-' )[1] ); int ia = O.IndexOf( a ); if( K.Is( a, b ) ) { Console.WriteLine( "  " + a + " must stand before " + b ); continue; } var M = O.Skip( ia ).Where( x => x == b || K.Is( x, b ) ).ToList(); var S = new HashSet<int>( M ); Console.WriteLine( "  " + M.Count + " items brought before " + a ); O = O.Take( ia ).Concat( M ).Concat( O.Skip( ia ).Where( x => !S.Contains( x ) ) ).ToList(); }
			File.WriteAllLines( sOut, O.Select( z => z + "\t0" ) );
		}
	}
}
