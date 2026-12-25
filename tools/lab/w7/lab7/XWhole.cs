using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	static class XWhole {
		public static string Say( SExp x ) { var S = new List<string>(); int k0 = 0; foreach( int e in x.End ) { S.Add( string.Join( " ", x.F.Skip( k0 ).Take( e - k0 ).Select( u => u == 0xffff ? "-" : u + "" ) ) ); k0 = e; } return x.Val.ToString( "0.##" ) + ": " + string.Join( " | ", S ); }
		// (random orders, random choices, but an experiment with one of a pair's faces must have the other: "a+b"): whole decodings
		public static void Run( List<LList> Ls, string sList, int n, int seed, string sPairs, string sOut ) {
			var K = new Links( Ls ); K.Close(); LList l = Ls.First( z => z.Name == sList ); var R = new Random( seed ); var T = new Tgt( l ); int nEnd = 0; var Pr = sPairs.Split( ',' ).Where( z => z != "" ).Select( z => z.Split( '+' ).Select( int.Parse ).ToArray() ).ToList(); var D = new SortedDictionary<int,int>(); var Left = new Dictionary<int,int>(); var Ex = new Dictionary<string,int>();
			for( int t = 0; t < n; t++ ) {
				var O = K.Topo( R, null ); T.Init( Links.Put( l, O ) ); int nIn = 0; var S = new List<string>();
				while( true ) {
					var F = new List<int>();
					for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) { int j; SExp x = T.Sim.BestExperiment( i, out j ); if( Pr.Any( p => x.F.Any( u => u == p[0] ) != x.F.Any( u => u == p[1] ) ) ) continue; if( T.Fits( x ) > 0 ) F.Add( i ); }
					if( F.Count == 0 ) break; int b = F[R.Next( F.Count )]; int jj; SExp w = T.Sim.BestExperiment( b, out jj ); T.Fits( w ); nIn += w.F.Count( u => u != 0xffff ); S.Add( Say( w ) ); T.Commit( b, w );
				}
				{ int c; D.TryGetValue( nIn, out c ); D[nIn] = c + 1; } if( nIn < T.N && nIn > 500 ) for( int i = 0; i < T.nMaxV && i < T.N; i++ ) if( !T.Have[i] ) { int c; Left.TryGetValue( i, out c ); Left[i] = c + 1; }
				if( nIn == T.N ) { foreach( string s in S ) { int c; Ex.TryGetValue( s, out c ); Ex[s] = c + 1; } if( nEnd++ == 0 ) { File.WriteAllLines( sOut, O.Select( z => z + "\t0" ) ); foreach( string s in S ) Console.WriteLine( "    " + s ); } }
			}
			Console.WriteLine( "  whole " + nEnd + " of " + n + "; depths " + string.Join( " ", D.Reverse().Take( 12 ).Select( z => z.Key + ":" + z.Value ) ) + "; left: " + string.Join( " ", Left.OrderByDescending( z => z.Value ).Take( 25 ).Select( z => "L" + z.Key + ":" + z.Value ) ) );
			Console.WriteLine( "  experiments in every whole one: " + Ex.Count( z => z.Value == nEnd ) + ", in all " + Ex.Count );
		}
	}
}
