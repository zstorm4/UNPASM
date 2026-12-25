using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XTell {
		// (every round of an order: the places looked at, what was found there and its worth; then where given ids stand)
		public static void Run( List<LList> Ls, string sList, string sOrd, int[] Ids ) {
			var K = new Links( Ls ); K.Close(); LList l = Ls.First( z => z.Name == sList ); var O = File.ReadAllLines( sOrd ).Select( z => int.Parse( z.Split( '\t' )[0] ) ).ToList(); var It = new List<int>(); var P = Links.Put( l, O, It ); var T = new Tgt( l ); T.Init( P ); string sF; Links.FirstUse( l, P, out sF ); Console.WriteLine( "  late:" + sF );
			var Pos = new int[T.N]; for( int i = 0; i < T.N; i++ ) Pos[T.Id[i]] = i; var In = new int[T.N]; int nIn = 0, nR = 0;
			while( nIn < T.N ) {
				T.Sim.Round(); SExp w = T.Sim.RoundWon; int at = T.Sim.RoundWonAt; int r = T.Fits( w ); int k = 0; Console.WriteLine( "r" + nR + " " + nIn + " in: " + string.Join( " ", T.Sim.RoundFaces.Select( ( f, q ) => T.Sim.RoundStarts[q] + ":" + (f < 0 ? "=" : f + "/id" + T.Id[f] + "(" + T.Sim.RoundOf[k++].Val.ToString( "0.#" ) + ")") ) ) + (r > 0 ? "" : " ODD") );
				if( r <= 0 ) { SExp bx = null; for( int f = 0; f < T.N; f++ ) if( T.Sim.StripId[f] < 0 ) { int j; SExp x = T.Sim.BestExperiment( f, out j ); if( T.Fits( x ) > 0 ) { if( x.Val >= w.Val ) Console.WriteLine( "     right: " + f + "/id" + T.Id[f] + " worth " + x.Val ); if( T.Sim.RoundFaces.Contains( f ) && (bx == null || x.Val > bx.Val) ) { bx = x; at = f; } } } if( bx == null ) { Console.WriteLine( "no head right" ); return; } w = bx; }
				foreach( ushort u in w.F ) if( u != 0xffff ) { In[u] = nR; nIn++; } T.Commit( at, w ); nR++;
			}
			foreach( int i in Ids ) { int it = It[Pos[i]]; int lo = -1, hi = T.N; for( int q = 0; q < T.N; q++ ) { if( K.Is( It[q], it ) ) lo = Math.Max( lo, q ); if( K.Is( it, It[q] ) ) hi = Math.Min( hi, q ); } Console.WriteLine( "  id " + i + " item " + it + " at " + Pos[i] + ", between " + lo + " and " + hi + ", in at round " + In[i] + ", " + string.Join( ",", P[Pos[i]] ) ); }
		}
	}
}
