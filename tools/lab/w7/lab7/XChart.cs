using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
namespace Unpasm {
	// (a volume's charts as pasm makes them, from the kind's order: neighbours' links three to a triangle, seeds, boxes, places; triangles retail does not draw count in, but only drawn ones are compared)
	class XChart {
		public int Vol, W, H, N; public float Lumel; public int[][] C; int[] TVol, Unlit, Item, Side, Ch, Ax; float[][] Nr, P; int[][] Nb; public Dictionary<int,int> Its = new Dictionary<int,int>(); List<int[]> Slots = new List<int[]>(); Dictionary<int,List<int>>[] Of; HashSet<int>[] Under; int[] Size; bool[] CMine;
		public List<int> Hot = new List<int>(), HotKept = new List<int>(); Dictionary<ulong,double> Known = new Dictionary<ulong,double>(); public List<string> Say; public List<string> Seq = Environment.GetEnvironmentVariable( "W7_SEQ" ) == null ? null : new List<string>();
		public static List<XChart> Load( string f ) {
			var R = new List<XChart>(); XChart c = null; int nc = 0, nt = 0; var I = CultureInfo.InvariantCulture;
			foreach( string l in File.ReadLines( f ) ) { var a = l.Split( '\t' );
				if( a[0] == "vol" ) { c = new XChart { Vol = int.Parse( a[1] ), W = int.Parse( a[2] ), H = int.Parse( a[3] ), Lumel = float.Parse( a[4], I ), N = int.Parse( a[5] ), C = new int[int.Parse( a[6] )][] }; int n = c.N; c.TVol = new int[n]; c.Unlit = new int[n]; c.Item = new int[n]; c.Side = new int[n]; c.Ch = new int[n]; c.Ax = new int[n]; c.Nr = new float[n][]; c.P = new float[n][]; c.Nb = new int[n][]; nc = nt = 0; R.Add( c ); }
				else if( a[0] == "c" ) c.C[nc++] = a.Skip( 1 ).Select( int.Parse ).ToArray();
				else if( a[0] == "t" ) { c.TVol[nt] = int.Parse( a[1] ); c.Unlit[nt] = int.Parse( a[2] ); c.Item[nt] = int.Parse( a[3] ); c.Side[nt] = int.Parse( a[4] ); c.Ch[nt] = int.Parse( a[5] ); c.Nr[nt] = a[6].Split( ' ' ).Select( z => float.Parse( z, I ) ).ToArray(); c.P[nt] = a[7].Split( ' ' ).Select( z => float.Parse( z, I ) ).ToArray(); c.Ax[nt] = LightPack._Axis( c.Nr[nt] ); c.Nb[nt] = a[8] == "" ? new int[0] : a[8].Split( ' ', ',' ).Select( int.Parse ).ToArray(); nt++; }
			}
			foreach( XChart x in R ) x._Set(); return R;
		}
		void _Set() {
			var G = Enumerable.Range( 0, N ).Where( i => Item[i] >= 0 ).GroupBy( i => TVol[i] * 2 + Side[i] ).ToList(); Of = G.Select( g => g.GroupBy( i => Item[i] ).ToDictionary( q => q.Key, q => q.ToList() ) ).ToArray(); foreach( var g in G ) Slots.Add( g.OrderBy( i => i ).ToArray() );
			foreach( int i in Enumerable.Range( 0, N ).Where( i => Item[i] >= 0 ) ) Its[Item[i]] = 1;
			Under = C.Select( c => new HashSet<int>( Enumerable.Range( 0, C.Length ).Where( d => C[d][1] < c[1] && C[d][0] < c[0] + c[2] && c[0] < C[d][0] + C[d][2] ) ) ).ToArray(); Size = C.Select( c => c[4] ).ToArray(); CMine = new bool[C.Length]; for( int i = 0; i < N; i++ ) if( Ch[i] >= 0 && Item[i] >= 0 ) CMine[Ch[i]] = true;
		}
		static bool _Place( int[] Top, int W, int H, int w, int h, out int nAt, out int nLow ) { nAt = -1; nLow = H; for( int x = 0; x + w <= W; x++ ) { int n = 0; bool ok = true; for( int k = 0; k < w; k++ ) { if( Top[x + k] >= nLow ) { ok = false; x += k; break; } if( Top[x + k] > n ) n = Top[x + k]; } if( ok ) { nAt = x; nLow = n; } } return nAt >= 0 && nLow + h <= H; }
		void _Box( List<int> Ct, out int w, out int h ) { var c = new LightPack.Chart(); c.Tris = Enumerable.Range( 0, Ct.Count ).ToList(); var T = Ct.Select( i => new LightPack.Tri { P = P[i], N = Nr[i] } ).ToList(); LightPack._Boxes( T, new List<LightPack.Chart> { c }, Lumel ); w = Math.Min( Math.Max( c.W, 6 ), W ); h = Math.Min( Math.Max( c.H, 6 ), H ); }
		public double Cost( List<int> Order, bool bSay ) {
			ulong key = 14695981039346656037UL; var Q = new List<int>( Its.Count ); foreach( int i in Order ) if( Its.ContainsKey( i ) ) { Q.Add( i ); key = (key ^ (ulong)i) * 1099511628211UL; key ^= key >> 29; }
			double was; if( !bSay && Known.TryGetValue( key, out was ) ) return was;
			var Perm = new int[N]; for( int i = 0; i < N; i++ ) Perm[i] = i; for( int g = 0; g < Slots.Count; g++ ) { int k = 0; List<int> L; foreach( int i in Q ) if( Of[g].TryGetValue( i, out L ) ) foreach( int t in L ) Perm[Slots[g][k++]] = t; }
			var Rk = new int[N]; for( int k = 0; k < N; k++ ) Rk[Perm[k]] = k; var E = new int[N * 3]; for( int k = 0; k < E.Length; k++ ) E[k] = -1; var nF = new int[N]; var Nx = new int[64]; 
			for( int k = 0; k < N; k++ ) { if( nF[k] >= 3 ) continue; int m = 0; int[] nb = Nb[Perm[k]]; for( int z = 0; z < nb.Length; z += 3 ) { int r = Rk[nb[z]]; if( r <= k || m == 64 ) continue; int v = r * 16 + nb[z + 1] * 4 + nb[z + 2], j = m++; while( j > 0 && Nx[j - 1] > v ) { Nx[j] = Nx[j - 1]; j--; } Nx[j] = v; } for( int j = 0; j < m && nF[k] < 3; j++ ) { int r = Nx[j] >> 4; E[3 * k + (Nx[j] >> 2 & 3)] = r; nF[k]++; E[3 * r + (Nx[j] & 3)] = k; nF[r]++; } }
			double bad = 0; Hot.Clear(); var Taken = new bool[N]; var Top = new int[W]; var Seen = new bool[C.Length]; var Todo = new Stack<int>(); var Ct = new List<int>();
			for( int k0 = 0; k0 < N; k0++ ) {
				int t0 = Perm[k0]; if( Taken[k0] || TVol[t0] != Vol || Unlit[t0] == 1 ) continue; float[] n0 = Nr[t0]; Taken[k0] = true; Ct.Clear(); Ct.Add( t0 ); Todo.Push( k0 );
				while( Todo.Count > 0 ) { int k = Todo.Pop(); for( int e = 0; e < 3; e++ ) { int z = E[3 * k + e]; if( z < 0 || Taken[z] ) continue; int tz = Perm[z]; if( Unlit[tz] == 1 || TVol[tz] != Vol ) continue; float[] q = Nr[tz]; float d = n0[0] * q[0] + n0[1] * q[1] + n0[2] * q[2]; if( !(d > 0.9f) || Ax[tz] != Ax[t0] ) continue; Taken[z] = true; Ct.Add( tz ); Todo.Push( z ); } }
				int r0 = -1, nIn = 0, nDrawn = 0; bool mine = false; foreach( int t in Ct ) { if( Item[t] >= 0 ) mine = true; if( Ch[t] < 0 ) continue; nDrawn++; if( r0 < 0 ) r0 = Ch[t]; if( Ch[t] == r0 ) nIn++; }
				int w, h, u, v;
				if( r0 < 0 ) { _Box( Ct, out w, out h ); if( _Place( Top, W, H, w, h, out u, out v ) ) for( int k = 0; k < w; k++ ) Top[u + k] = Math.Max( Top[u + k], v + h ); if( bSay ) Say.Add( "vol " + Vol + ": hidden alone " + w + "x" + h + " at " + u + "," + v + ": " + _S( Ct ) ); continue; }
				mine |= CMine[r0]; double b = 0; string why = ""; int[] c = C[r0];
				if( nIn != Size[r0] || nDrawn != nIn ) { b += 1 + Math.Min( 2, .05 * (Size[r0] - nIn + nDrawn - nIn) ); why = "shape: " + (Size[r0] - nIn) + " missing, " + (nDrawn - nIn) + " too many"; }
				else if( nDrawn != Ct.Count ) { _Box( Ct, out w, out h ); if( w != c[2] || h != c[3] ) { b += 1; why = "box " + w + "x" + h; } }
				if( !Seen[r0] ) { bool ok = true; foreach( int d in Under[r0] ) if( !Seen[d] ) { ok = false; break; } if( ok ) ok = _Place( Top, W, H, c[2], c[3], out u, out v ) && u == c[0] && v == c[1]; if( !ok ) { b += 1; why += " place"; if( bSay ) { int u9, v9; _Place( Top, W, H, c[2], c[3], out u9, out v9 ); why += " goes to " + u9 + "," + v9 + " under not begun: " + string.Join( " ", Under[r0].Where( d => !Seen[d] ).Select( d => C[d][0] + "," + C[d][1] ) ); } } if( bSay && Seq != null ) Seq.Add( Item[t0] + ">" + string.Join( ",", c.Take( 4 ) ) + (ok ? "" : "!") ); Seen[r0] = true; for( int k = 0; k < c[2]; k++ ) Top[c[0] + k] = Math.Max( Top[c[0] + k], c[1] + c[3] ); }
				if( b > 0 && mine ) { bad += b; foreach( int t in Ct ) if( Item[t] >= 0 ) Hot.Add( Item[t] ); if( bSay ) Say.Add( "vol " + Vol + ": retail's " + string.Join( ",", c ) + " " + why + ": " + _S( Ct ) + " | retail " + _S( Enumerable.Range( 0, N ).Where( t => Ch[t] == r0 ).ToList() ) ); }
				else if( b > 0 && bSay ) Say.Add( "vol " + Vol + ": other kinds' " + string.Join( ",", c ) + " " + why );
			}
			if( bSay && Seq != null ) { Say.Add( "seq " + Vol + ": " + string.Join( " ", Seq ) ); Seq.Clear(); } if( Known.Count > 300000 ) Known.Clear(); Known[key] = bad; return bad;
		}
		string _S( List<int> Ct ) { return string.Join( " ", Ct.Take( 60 ).Select( t => Item[t] < 0 ? "k" : Item[t] + (Ch[t] < 0 ? "h" : "") ) ); }
	}
}
