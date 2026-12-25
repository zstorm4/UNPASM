using System; using System.Collections.Generic; using System.Linq;
namespace Unpasm {
	static class XDub {
		// (pairs of items "a b" a line: how many links go from first copies to second, and back)
		public static void Run( List<LList> Ls, string sFile ) {
			var K = new Links( Ls ); Console.WriteLine( K.n + " items, " + K.Why.Count + " links, " + (K.Close() ? "no circle" : "CIRCLE") ); int g = 0;
			foreach( string sG in System.IO.File.ReadAllText( sFile ).Replace( "\r", "" ).Split( new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries ) ) {
				var P = sG.Split( '\n' ).Where( z => z != "" ).Select( z => z.Split( ' ' ).Select( int.Parse ).ToArray() ).ToList(); int ab = 0, ba = 0, aa = 0, no = 0; var L = new List<string>();
				foreach( var x in P ) foreach( var y in P ) { if( x == y ) { if( K.Is( x[0], x[1] ) ) ab++; if( K.Is( x[1], x[0] ) ) ba++; continue; } if( K.Is( x[0], y[1] ) ) ab++; if( K.Is( x[1], y[0] ) ) { ba++; if( L.Count < 12 ) L.Add( x[1] + ">" + y[0] ); } }
				Console.WriteLine( "object " + g++ + ": " + P.Count + " pairs; first before second " + ab + ", second before first " + ba + "  " + string.Join( " ", L ) );
			}
		}
	}
}
