using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XStart {
		// (with an order's edges: the starts that give id's strip as retail has it, before any round and after each big round of a decoding)
		public static void Run( List<LList> Ls, string sList, string sOrd, int id ) {
			var K = new Links( Ls ); K.Close(); LList l = Ls.First( z => z.Name == sList ); var W = new Dictionary<int,int>(); var X = new XFit( Ls, sList, "" ); var O = X.Near( File.ReadAllLines( sOrd ).Select( z => int.Parse( z.Split( '\t' )[0] ) ).ToList() ); var It = new List<int>(); var P = Links.Put( l, O, It ); var T = new Tgt( l ); T.Init( P );
			for( int r = 0; r < 60; r++ ) {
				var G = new List<string>(); int nw = 0; string w9 = ""; for( int f = 0; f < T.N; f++ ) if( T.Sim.StripId[f] < 0 ) { int j; SExp x = T.Sim.BestExperiment( f, out j ); if( !x.F.Any( u => u == id ) ) continue; if( T.Fits( x ) >= 0 ) G.Add( f + ":" + It[f] + "/id" + T.Id[f] + "(" + x.Val + ")" ); else { nw++; w9 = XWhole.Say( x ); } }
				Console.WriteLine( "  r" + r + ": right " + string.Join( " ", G ) + "; wrong " + nw + " e.g. " + w9 ); int bf = -1; SExp bx = null; for( int f = 0; f < T.N; f++ ) if( T.Sim.StripId[f] < 0 ) { int j; SExp x = T.Sim.BestExperiment( f, out j ); if( x.F.Any( u => u == id ) ) continue; if( T.Fits( x ) > 0 && (bx == null || x.Val > bx.Val) ) { bx = x; bf = f; } }
				if( bx == null || T.Have[id] ) break; T.Commit( bf, bx ); if( r > 12 ) break;
			}
		}
	}
}
