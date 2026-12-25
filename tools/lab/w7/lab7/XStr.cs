using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XStr {
		// (random whole decodings of a list: in which the strips come out in retail's turn, and which strip was committed before which in every one of those)
		public static void Run( List<LList> Ls, string sList, int n, int seed ) {
			var K = new Links( Ls ); LList l = Ls.First( z => z.Name == sList ); var R = new Random( seed ); var T = new Tgt( l ); int nW = 0, nOk = 0, S = T.Strip.Count; var B = new int[S, S]; var BW = new int[S, S]; var H = new SortedDictionary<int,int>();
			var Of = new int[T.N]; for( int i = 0; i < T.N; i++ ) Of[i] = -1; int at = l.nList; for( int s = 0; s < S; s++ ) for( int k = 0; k < T.Strip[s].Length; k++ ) Of[at++] = s;
			for( int t = 0; t < n; t++ ) {
				T.Init( Links.Put( l, K.Topo( R, null ) ) ); int nIn = 0, c = 0; var At = new int[S];
				while( true ) {
					var F = new List<int>(); for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) { int j; SExp x = T.Sim.BestExperiment( i, out j ); if( T.Fits( x ) > 0 ) F.Add( i ); }
					if( F.Count == 0 ) break; int b = F[R.Next( F.Count )]; int jj; SExp w = T.Sim.BestExperiment( b, out jj ); T.Fits( w ); foreach( ushort u in w.F ) if( u != 0xffff ) { nIn++; if( Of[u] >= 0 && At[Of[u]] == 0 ) At[Of[u]] = ++c; } T.Commit( b, w );
				}
				if( nIn < T.N ) continue; nW++; T.Sim.Finish(); int k9 = 0; while( k9 < S && T.StripAt.ContainsKey( F0( T.Sim.OutStrips[k9] ) ) && T.StripAt[F0( T.Sim.OutStrips[k9] )] == k9 ) k9++; { int h; H.TryGetValue( k9, out h ); H[k9] = h + 1; } bool ok = k9 == S; if( ok ) nOk++;
				for( int a = 0; a < S; a++ ) for( int b = 0; b < S; b++ ) if( At[a] < At[b] ) { BW[a, b]++; if( ok ) B[a, b]++; }
			}
			Console.WriteLine( sList + ": whole " + nW + ", strips in turn " + nOk + "; first out " + string.Join( " ", H.Select( z => z.Key + ":" + z.Value ) ) ); for( int a = 0; a < S; a++ ) for( int b = 0; b < S; b++ ) if( nOk > 0 && B[a, b] == nOk && BW[a, b] < nW ) Console.WriteLine( "  strip " + a + " (id " + Array.IndexOf( Of, a ) + ") before strip " + b + " (id " + Array.IndexOf( Of, b ) + ")" );
		}
		public static ulong F0( int[] I ) { for( int t = 0; t + 2 < I.Length; t++ ) { int a = I[t], b = I[t + 1], c = I[t + 2]; if( a == b || b == c || a == c ) continue; return Lab.K( (t & 1) == 0 ? new[] { a, b, c } : new[] { b, a, c } ); } return 0; }
	}
}
