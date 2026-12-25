using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	// the hard links between items, from every list: a vertex's only bringer before all that need it or a later one, packets, short lists
	class Links {
		public Dictionary<int,HashSet<int>> After = new Dictionary<int,HashSet<int>>(); public Dictionary<Tuple<int,int>,string> Why = new Dictionary<Tuple<int,int>,string>();
		public List<int> Items; public int n; public Dictionary<int,int> No = new Dictionary<int,int>(); public ulong[][] Reach; public int W;		// (Reach[a]: all after a, closed)
		public void Link( int a, int b, string s ) { if( a != b && After[a].Add( b ) ) Why[Tuple.Create( a, b )] = s; }
		public Links( List<LList> Ls ) {
			Items = Ls.SelectMany( l => l.Item ).Concat( Lab.Charts.SelectMany( h => h.Of.Keys ) ).Distinct().OrderBy( z => z ).ToList(); foreach( int i in Items ) { No[i] = n++; After[i] = new HashSet<int>(); }
			foreach( LList l in Ls ) {
				foreach( int u in l.P.SelectMany( t => t ).Where( v => v >= l.nLo ).Distinct().ToList() ) {
					var Can = new HashSet<int>(); for( int f = 0; f < l.P.Count; f++ ) if( Brings( l.P[f], u ) ) Can.Add( l.Item[f] ); if( Can.Count != 1 ) continue; int c = Can.First();
					for( int f = 0; f < l.P.Count; f++ ) if( l.P[f].Max() >= u ) Link( c, l.Item[f], "vertex " + u + " " + l.Name );
				}
				if( l.P.Count < 12 ) { for( int k = 1; k < l.P.Count; k++ ) Link( l.WantItem[k - 1], l.WantItem[k], "short " + l.Name ); }
				if( Environment.GetEnvironmentVariable( "NOPK" ) == null ) foreach( int[] p in l.Pk ) for( int k = 1; k < p.Length; k++ ) Link( p[k - 1], p[k], "packet " + l.Name );
			}
			foreach( LChart h in Lab.Charts ) foreach( int[] z in h.Links ) Link( z[0], z[1], "chart " + h.Vol );
			{ string x = Environment.GetEnvironmentVariable( "EXTRA" ); if( x != null ) foreach( string t in x.Split( ',' ) ) Link( int.Parse( t.Split( '-' )[0] ), int.Parse( t.Split( '-' )[1] ), "told" ); }
		}
		public static bool Brings( int[] t, int u ) { int at = Array.IndexOf( t, u ), next = u; if( at < 0 ) return false; for( int k = at + 1; k < 3; k++ ) if( t[k] > u ) { if( t[k] != next + 1 ) return false; next++; } for( int k = 0; k < at; k++ ) if( t[k] > u ) return false; return true; }
		// false: a circle
		public bool Close() {
			W = (n >> 6) + 1; Reach = new ulong[n][]; var O = Topo( null, null ); if( O == null ) return false;
			for( int q = n - 1; q >= 0; q-- ) { int i = No[O[q]]; var r = new ulong[W]; foreach( int b in After[O[q]] ) { int j = No[b]; r[j >> 6] |= 1UL << (j & 63); var s = Reach[j]; for( int w = 0; w < W; w++ ) r[w] |= s[w]; } Reach[i] = r; }
			return true;
		}
		public bool Is( int a, int b ) { if( !No.ContainsKey( a ) || !No.ContainsKey( b ) ) return false; int j = No[b]; return (Reach[No[a]][j >> 6] >> (j & 63) & 1) != 0; }
		// a linear order: random, or by a weight (least first)
		public List<int> Topo( Random R, Dictionary<int,double> Wt ) {
			var In = new int[n]; foreach( var kv in After ) foreach( int b in kv.Value ) In[No[b]]++;
			var Q = new List<int>(); for( int i = 0; i < n; i++ ) if( In[i] == 0 ) Q.Add( i ); var O = new List<int>( n );
			while( Q.Count > 0 ) { int k = 0; if( Wt != null ) { for( int j = 1; j < Q.Count; j++ ) if( Wt[Items[Q[j]]] < Wt[Items[Q[k]]] ) k = j; } else if( R != null ) k = R.Next( Q.Count ); int x = Q[k]; Q.RemoveAt( k ); O.Add( Items[x] ); foreach( int b in After[Items[x]] ) if( --In[No[b]] == 0 ) Q.Add( No[b] ); }
			return O.Count == n ? O : null;
		}
		public static bool FirstUse( LList l, List<int[]> P, out string s ) { int last = -1; s = ""; var S = new HashSet<int>(); int bad = 0; foreach( int[] t in P ) foreach( int v in t ) if( v >= l.nLo && S.Add( v ) ) { if( v < last ) { bad++; s += " " + v + "<" + last; } else last = v; } return bad == 0; }
		public static List<int[]> Put( LList l, List<int> O, List<int> It = null ) { var D = new Dictionary<int,List<int[]>>(); for( int i = 0; i < l.P.Count; i++ ) { List<int[]> h; if( !D.TryGetValue( l.Item[i], out h ) ) D[l.Item[i]] = h = new List<int[]>(); h.Add( l.P[i] ); } var R = new List<int[]>(); foreach( int i in O ) { List<int[]> h; if( D.TryGetValue( i, out h ) ) foreach( var t in h ) { R.Add( t ); if( It != null ) It.Add( i ); } } return R; }
	}
	static class XLink {
		public static void Run( List<LList> Ls, string sList, int n, int seed ) {
			var K = new Links( Ls ); Console.WriteLine( K.n + " items, " + K.Why.Count + " links, " + (K.Close() ? "no circle" : "A CIRCLE") );
			LList l = Ls.First( z => z.Name == sList ); var It = l.Item.Distinct().ToList(); long np = 0; foreach( int a in It ) foreach( int b in It ) if( K.Is( a, b ) ) np++; Console.WriteLine( "  " + sList + ": " + It.Count + " items, " + np + " of " + (long)It.Count * (It.Count - 1) / 2 + " pairs known" );
			var R = new Random( seed ); var T = new Tgt( l ); int nBest = 0; var L0 = new Dictionary<string,int>(); var H = new SortedDictionary<int,int>();
			for( int t = 0; t < n; t++ ) {
				var P = Links.Put( l, K.Topo( R, null ) ); string sF; if( t == 0 ) Console.WriteLine( "  first uses " + Links.FirstUse( l, P, out sF ) + sF );
				T.Init( P ); int nIn = 0, nR = 0; string s0 = null;
				while( true ) {
					var F = new List<int>(); for( int i = 0; i < T.N; i++ ) if( T.Sim.StripId[i] < 0 ) { int j; SExp x = T.Sim.BestExperiment( i, out j ); if( T.Fits( x ) > 0 ) F.Add( i ); }
					if( F.Count == 0 ) break; int b = F[R.Next( F.Count )]; int jj; SExp w = T.Sim.BestExperiment( b, out jj ); T.Fits( w );
					if( w.F.Any( u => u == 0 ) ) s0 = "val " + w.Val + ": " + string.Join( " ", w.F.Select( u => u == 0xffff ? "-" : u + "" ) ) + " ends " + string.Join( ",", w.End );
					nIn += w.F.Count( u => u != 0xffff ); nR++; T.Commit( b, w );
				}
				if( s0 != null ) { int c; L0.TryGetValue( s0, out c ); L0[s0] = c + 1; } { int c; H.TryGetValue( nIn / 20 * 20, out c ); H[nIn / 20 * 20] = c + 1; }
				
			}
			Console.WriteLine( "  depths " + string.Join( " ", H.Select( z => z.Key + ":" + z.Value ) ) );
			foreach( var kv in L0.OrderByDescending( z => z.Value ).Take( 12 ) ) Console.WriteLine( "  L0 " + kv.Value + "x " + kv.Key );
		}
	}
}
