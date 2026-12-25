using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	// XFit for lists with doubled triangles: a list's place is found by its corners, the first place still open of those alike; the strips compared index by index (so what a strip draws falsely beside a twin is asked for too)
	class XFitD {
		class Li {
			public LList L; public int N; public StripSim Sim = new StripSim(); public int[] FV, Id, It; public int MaxV; public double Cost; public int[][] Of; public ulong[][] Bf; public ulong[] Have; public int W; public int[][] Pl; public int[] ClsOf;
			public Dictionary<ulong,int> Cls = new Dictionary<ulong,int>(); public Dictionary<string,int> StripAt = new Dictionary<string,int>(); public List<int> HF = new List<int>(), HT = new List<int>(), HA = new List<int>(); public int Odd, FU; public string Say = ""; public object[] Lc; public SExp[] Lx; public int[] Pred; public int[][] Rules;
		}
		List<LList> Ls; public Links K; List<Li> A = new List<Li>(); string sMain; double wFU = 3; public double Lim = 1e9; bool bChart;
		static string Key( int[] I ) { return string.Join( ",", I ); }
		public XFitD( List<LList> ls, string sm, bool bCh ) {
			Ls = ls; sMain = sm; bChart = bCh; K = new Links( ls ); if( !K.Close() ) throw new Exception( "circle" );
			foreach( LList l in ls ) if( l.P.Count >= 12 ) {
				var q = new Li { L = l, N = l.P.Count, MaxV = l.P.Max( t => t.Max() ), W = (l.nList >> 6) + 1 }; q.Have = new ulong[q.W]; q.Of = new int[K.n][]; q.ClsOf = new int[q.N]; var Pls = new List<List<int>>();
				for( int f = 0; f < q.N; f++ ) { int i = K.No[l.Item[f]]; q.Of[i] = (q.Of[i] ?? new int[0]).Concat( new[] { f } ).ToArray(); ulong u = Lab.K( l.P[f] ); int c; if( !q.Cls.TryGetValue( u, out c ) ) { q.Cls[u] = c = Pls.Count; Pls.Add( new List<int>() ); } q.ClsOf[f] = c; }
				for( int i = 0; i < l.nList; i++ ) { int c; if( q.Cls.TryGetValue( Lab.K( l.Want[i] ), out c ) ) Pls[c].Add( i ); else Console.WriteLine( "  " + l.Name + ": list face " + i + " is not in the source" ); } q.Pl = Pls.Select( z => z.ToArray() ).ToArray();
				for( int s = 0; s < l.SI.Count; s++ ) { string k = Key( l.SI[s] ); if( q.StripAt.ContainsKey( k ) ) Console.WriteLine( "  " + l.Name + ": strip " + s + " twice" ); else q.StripAt[k] = s; }
				// (before each list face: those that were as good at its step)
				q.Bf = new ulong[l.nList][]; for( int i = 0; i < l.nList; i++ ) q.Bf[i] = new ulong[q.W]; var Ca = new Queue<int>(); var In = new HashSet<int>();
				for( int a = 0; a < l.nList; a++ ) { Func<int,int> H = b => l.Want[b].Count( v => In.Contains( v ) ); int ha = H( a ); for( int b = a + 1; b < l.nList; b++ ) if( H( b ) == ha ) q.Bf[b][a >> 6] |= 1UL << (a & 63); foreach( int v in l.Want[a] ) { if( In.Contains( v ) ) continue; if( Ca.Count == 18 ) In.Remove( Ca.Dequeue() ); Ca.Enqueue( v ); In.Add( v ); } }
				{ string nd = Environment.GetEnvironmentVariable( "TURN" ); if( nd != null ) foreach( string g in nd.Split( ';' ) ) if( g.StartsWith( l.Name + ":" ) ) q.Rules = g.Split( ':' )[1].Split( ',' ).Select( z => z.Split( '>' ).Select( int.Parse ).ToArray() ).ToArray(); }
				A.Add( q );
			}
		}
		// (an experiment's strips against retail's: the strips it closes in Need, its small faces' classes in Seq)
		int _Shape( Li q, SExp x ) {
			if( x.Shape != 0 ) return x.Shape; var S = new List<int>(); var T = new List<int>(); x.Shape = 1;
			foreach( SPiece p in q.Sim.Pieces( x ) ) {
				if( p.Count >= 12 ) { int s; if( !q.StripAt.TryGetValue( Key( StripSim.Indices( q.Sim.Faces( p ) ) ), out s ) ) { x.Shape = -1; break; } T.Add( s ); }
				else for( int g = 0; g < p.G.Length; g++ ) { if( p.G[g] < 0 ) { g += 2; continue; } int c = q.ClsOf[p.G[g]]; if( q.Pl[c].Length == 0 ) { x.Shape = -1; break; } S.Add( c ); } if( x.Shape < 0 ) break;
			}
			x.Seq = S.ToArray(); x.Need = T.ToArray(); return x.Shape;
		}
		ulong[] _Now = new ulong[64]; bool[] _Str = new bool[400];
		bool _Fit( Li q, SExp x, bool bPut = false ) {
			if( x.Shape < 0 || _Shape( q, x ) < 0 ) return false; foreach( int s in x.Need ) { if( _Str[s] ) return false; if( q.Rules != null ) foreach( int[] z in q.Rules ) if( z[1] == s && !_Str[z[0]] && Array.IndexOf( x.Need, z[0] ) < 0 ) return false; } int W = q.W; Array.Copy( q.Have, _Now, W );
			foreach( int c in x.Seq ) { int at = -1; foreach( int z in q.Pl[c] ) if( (_Now[z >> 6] >> (z & 63) & 1) == 0 ) { at = z; break; } if( at < 0 ) return false; ulong[] b = q.Bf[at]; for( int w = 0; w < W; w++ ) if( (b[w] & ~_Now[w]) != 0 ) return false; _Now[at >> 6] |= 1UL << (at & 63); }
			if( bPut ) { Array.Copy( _Now, q.Have, W ); foreach( int s in x.Need ) { _Str[s] = true; if( StripTurn != null && s < StripTurn.Length ) StripTurn[s] = ++nTurn9; } } return true;
		}
		string _WhyNot( Li q, SExp x ) { string t = string.Join( " | ", XWhole.Say( x ).Split( new[] { ": " }, StringSplitOptions.None ).Last().Split( '|' ).Select( g => string.Join( " ", g.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries ).Select( z => z == "-" ? z : q.L.Item[int.Parse( z )] + "" ) ) ) ); if( x.Shape < 0 ) return "not retail's: " + t; foreach( int s in x.Need ) { if( _Str[s] ) return "strip " + s + " is in: " + t; if( q.Rules != null ) foreach( int[] z in q.Rules ) if( z[1] == s && !_Str[z[0]] ) return "strip " + s + " waits for " + z[0] + ": " + t; } Array.Copy( q.Have, _Now, q.W ); foreach( int c in x.Seq ) { int at = -1; foreach( int z in q.Pl[c] ) if( (_Now[z >> 6] >> (z & 63) & 1) == 0 ) { at = z; break; } if( at < 0 ) return "no place left: " + t; for( int b = 0; b < at; b++ ) if( (q.Bf[at][b >> 6] >> (b & 63) & 1) != 0 && (_Now[b >> 6] >> (b & 63) & 1) == 0 ) return "place " + at + " waits for " + b + " (" + string.Join( ",", q.L.Want[b] ) + " item " + q.L.WantItem[b] + "): " + t; _Now[at >> 6] |= 1UL << (at & 63); } return "right: " + t; }
		// (bWhole: any start that does, the places forgotten: how far; Rnd: which)
		double _Cost( Li q, List<int> O, bool bSay, Random Wh = null ) {
			LList l = q.L; int N = q.N; if( q.FV == null ) { q.FV = new int[N * 3]; q.Id = new int[N]; q.It = new int[N]; q.Lc = new object[N]; q.Lx = new SExp[N]; } int n = 0;
			foreach( int i in O ) if( q.Of[i] != null ) foreach( int f in q.Of[i] ) { int[] t = l.P[f]; q.FV[3 * n] = t[0]; q.FV[3 * n + 1] = t[1]; q.FV[3 * n + 2] = t[2]; q.Id[n] = f; q.It[n++] = i; }
			q.HF.Clear(); q.HT.Clear(); q.HA.Clear(); q.Odd = 0; double c = 0; int[] FV = q.FV;
			{ int last = -1, bad = 0; var S = new HashSet<int>(); for( int f = 0; f < 3 * N; f++ ) { int v = FV[f]; if( v < l.nLo || !S.Add( v ) ) continue; if( v < last ) { bad++; int g = 0; while( g < f && FV[g] <= v ) g++; for( int h = 0; h < 3 * N; h++ ) if( FV[h] == v ) { q.HF.Add( q.It[h / 3] ); q.HT.Add( g / 3 ); } } else last = v; } q.FU = bad; c += wFU * bad; if( c > Lim ) return c; }
			q.Sim.Init( FV, N, q.MaxV, q.Id ); StripSim M = q.Sim; M.Hold = true; Array.Clear( q.Have, 0, q.W ); Array.Clear( _Str, 0, _Str.Length ); Array.Clear( q.Lc, 0, N ); int nIn = 0, nR = 0; string s9 = "";
			while( nIn < N ) {
				if( Wh != null ) {
					var F = new List<int>(); for( int f = 0; f < N; f++ ) if( M.StripId[f] < 0 ) { object co0 = M.CompOf( f ); SExp x0; if( q.Lc[f] == co0 ) x0 = q.Lx[f]; else { int j; x0 = M.BestExperiment( f, out j ); q.Lc[f] = co0; q.Lx[f] = x0; } if( _Fit( q, x0 ) ) F.Add( f ); }
					if( F.Count == 0 ) return N - nIn; int f1 = F[Wh.Next( F.Count )]; SExp y = q.Lx[f1]; _Fit( q, y, true ); foreach( ushort u in y.F ) if( u != 0xffff ) nIn++; M.CommitAt( f1, y ); continue;
				}
				M.Round(); SExp w = M.RoundWon; if( w == null ) break; int at = M.RoundWonAt;
				if( !_Fit( q, w ) ) {
					q.Odd++; int k = 0, bf = -1; SExp bx = null; double pen = 2; var Hd = new List<KeyValuePair<int,SExp>>(); foreach( int f in M.RoundFaces ) if( f >= 0 ) Hd.Add( new KeyValuePair<int,SExp>( f, M.RoundOf[k++] ) );
					foreach( var h in Hd ) if( _Fit( q, h.Value ) && (bx == null || h.Value.Val > bx.Val) ) { bx = h.Value; bf = h.Key; }
					if( bx != null ) foreach( var h in Hd ) if( h.Value.Val >= bx.Val && h.Key != bf ) { pen += .5; if( !_Fit( q, h.Value ) ) q.HA.Add( q.It[h.Key] ); }
					bool bNone = bx == null; if( bNone || q.Odd < 8 ) for( int f = 0; f < N; f++ ) if( M.StripId[f] < 0 ) { SExp x; object co = M.CompOf( f ); if( q.Lc[f] == co ) x = q.Lx[f]; else { int j; x = M.BestExperiment( f, out j ); q.Lc[f] = co; q.Lx[f] = x; } if( !(x.Val >= w.Val || (bNone && (bx == null || x.Val > bx.Val))) || !_Fit( q, x ) ) continue; if( x.Val >= w.Val ) { q.HF.Add( q.It[f] ); q.HT.Add( M.RoundStarts[(f + nR) % M.RoundStartCount] ); } if( bNone && (bx == null || x.Val > bx.Val) ) { bx = x; bf = f; } }
					if( bNone ) { pen = 4; if( bx != null && bx.Val < w.Val ) pen += .5 * Hd.Count( h => h.Value.Val > bx.Val ); foreach( var h in Hd ) q.HA.Add( q.It[h.Key] ); }
					if( bSay ) s9 += " r" + nR + "(" + nIn + " in):" + pen + (bx == null ? " DEAD" : " " + bx.Val.ToString( "0.#" ) + "<" + w.Val.ToString( "0.#" ) + (Environment.GetEnvironmentVariable( "DET" ) == null ? "" : "\n      looked " + string.Join( " ", M.RoundStarts.Take( M.RoundStartCount ) ) + "\n      heads " + string.Join( " ", Hd.Select( h => h.Key + ":" + q.It[h.Key] + "(" + h.Value.Val.ToString( "0.#" ) + (_Fit( q, h.Value ) ? "+" : "-") + ")" ) ) + string.Concat( Hd.Where( h => h.Value.Val >= (bx == null ? 0 : bx.Val) ).Select( h => "\n        " + h.Key + " " + h.Value.Val.ToString( "0.#" ) + " " + _WhyNot( q, h.Value ) ) ) + "\n      right anywhere " + string.Join( " ", Enumerable.Range( 0, N ).Where( f => M.StripId[f] < 0 ).Select( f => { int j; return new { f, x = M.BestExperiment( f, out j ) }; } ).Where( z => _Fit( q, z.x ) ).Select( z => z.f + ":" + q.It[z.f] + "(" + z.x.Val.ToString( "0.#" ) + ")" ) )));
					if( bx == null ) { c += 30 + (N - nIn) * 1.5; break; } c += pen * (nIn < N / 2 ? 1.5 : 1); if( c > Lim ) return c; w = bx; at = bf;
				}
				if( bSay && Environment.GetEnvironmentVariable( "TRV" ) != null && l.Name == sMain ) { var Vs = Environment.GetEnvironmentVariable( "TRV" ).Split( ',' ); Console.WriteLine( "  v" + nR + " " + string.Join( " ", Enumerable.Range( 0, N ).Where( f => M.StripId[f] < 0 && Vs.Contains( q.It[f] + "" ) ).Select( f => { int j; SExp x = M.BestExperiment( f, out j ); return f + ":" + q.It[f] + "(" + x.Val.ToString( "0.#" ) + (_Fit( q, x ) ? "+" : "-") + ")"; } ) ) ); }
				if( bSay && Environment.GetEnvironmentVariable( "TRC" ) == l.Name ) { int k3 = 0; Console.WriteLine( "  r" + nR + " " + nIn + " in: " + string.Join( " ", M.RoundFaces.Select( ( f, z ) => M.RoundStarts[z] + ":" + (f < 0 ? "=" : f + "/" + q.It[f] + "(" + M.RoundOf[k3].Val.ToString( "0.#" ) + (_Fit( q, M.RoundOf[k3++] ) ? "+" : "-") + ")") ) ) + "  puts in " + w.Val.ToString( "0.#" ) + (w.Need.Length > 0 ? " strips " + string.Join( ",", w.Need ) : "") ); }
				_Fit( q, w, true ); foreach( ushort u in w.F ) if( u != 0xffff ) nIn++; M.CommitAt( at, w ); nR++;
			}
			if( Wh != null ) return 0;
			if( q.Odd == 0 ) { M.Finish(); int k = 0, n9 = l.SI.Count; while( k < n9 && k < M.OutStrips.Count && M.OutStrips[k].SequenceEqual( l.SI[k] ) ) k++; if( k < n9 ) { c += 2 + .5 * (n9 - k); if( bSay ) s9 += " strips in turn " + k + " of " + n9; } int k2 = 0; while( k2 < l.nList && k2 < M.OutList.Count && Lab.K( l.P[q.Id[M.OutList[k2]]] ) == Lab.K( l.Want[k2] ) ) k2++; if( k2 < l.nList ) { c += 3; if( bSay ) s9 += " list in turn " + k2 + " of " + l.nList; } }
			q.Say = s9; return c;
		}
		// (random paths of one order that go to the end: which strip went in before which wherever the strips come out in retail's turn)
		public void Turns( List<int> S0, int nTry ) {
			var O = S0.Select( z => K.No[z] ).ToList(); Li q = A.First( z => z.L.Name == sMain ); int S = q.L.SI.Count, nW = 0, nOk = 0; var B = new int[S, S]; var BW = new int[S, S]; var H = new SortedDictionary<int,int>(); Action<int[]> See = At => { nW++; q.Sim.Finish(); int k = 0; while( k < S && q.Sim.OutStrips[k].SequenceEqual( q.L.SI[k] ) ) k++; { int h; H.TryGetValue( k, out h ); H[k] = h + 1; } bool ok = k == S; if( ok ) nOk++; for( int a = 0; a < S; a++ ) for( int b = 0; b < S; b++ ) if( At[a] < At[b] ) { BW[a, b]++; if( ok ) B[a, b]++; } };
			StripTurn = new int[S]; if( _Cost( q, O, false ) < 20 && q.Odd == 0 ) Console.WriteLine( "  now: " + string.Join( " ", Enumerable.Range( 0, S ).OrderBy( z => StripTurn[z] ) ) );
			for( int t = 0; t < nTry; t++ ) { StripTurn = new int[S]; if( _Cost( q, O, false, new Random( t ) ) == 0 ) See( StripTurn ); } var Now = new int[S]; StripTurn = Now; _Cost( q, O, false );
			Console.WriteLine( "  whole " + nW + ", in turn " + nOk + "; first out " + string.Join( " ", H.Select( z => z.Key + ":" + z.Value ) ) ); for( int a = 0; a < S; a++ ) for( int b = 0; b < S; b++ ) if( nOk > 0 && B[a, b] == nOk && BW[a, b] < nW ) Console.WriteLine( "  strip " + a + " before " + b + (Now[a] < Now[b] ? "" : "   NOT SO NOW") );
		}
		int[] StripTurn; int nTurn9;
		public void Whole( List<int> S, int nTry, int seed ) { var O = S.Select( z => K.No[z] ).ToList(); foreach( Li q in A ) { int nOk = 0, best = 9999; for( int t = 0; t < nTry; t++ ) { int left = (int)_Cost( q, O, false, new Random( seed + t ) ); if( left == 0 ) nOk++; best = Math.Min( best, left ); } Console.WriteLine( "  " + q.L.Name + ": whole on " + nOk + " of " + nTry + " paths, least left " + best ); } }
		static bool _Place( int[] Top, int W, int H, int w, int h, int[] R ) { int nAt = -1, nLow = H; for( int x = 0; x + w <= W; x++ ) { int n = 0; bool ok = true; for( int k = 0; k < w; k++ ) { if( Top[x + k] >= nLow ) { ok = false; x += k; break; } if( Top[x + k] > n ) n = Top[x + k]; } if( ok ) { nAt = x; nLow = n; } } R[0] = nAt; R[1] = nLow; return nAt >= 0 && nLow + h <= H; }
		int[] _Pl = new int[2]; double cCh;
		public static List<XChart> Full = Environment.GetEnvironmentVariable( "W7_FULL" ) == null ? null : XChart.Load( Environment.GetEnvironmentVariable( "W7_FULL" ) );
		public static List<XSum> Sums = Environment.GetEnvironmentVariable( "W7_SUM" ) == null ? null : XSum.Load( Environment.GetEnvironmentVariable( "W7_SUM" ) ); static HashSet<string> OnlyS = Environment.GetEnvironmentVariable( "W7_SUMONLY" ) == null ? null : new HashSet<string>( Environment.GetEnvironmentVariable( "W7_SUMONLY" ).Split( ',' ) ); static double wS = double.Parse( Environment.GetEnvironmentVariable( "W7_SUMW" ) ?? "0.1", System.Globalization.CultureInfo.InvariantCulture );
		double _Sums( List<int> O, bool bSay ) { if( Sums == null ) return 0; double c = 0; var S9 = O.Select( z => K.Items[z] ).ToList(); foreach( XSum g in Sums ) { int d = g.Cost( S9 ); bool b = OnlyS == null || OnlyS.Contains( g.Name ); if( bSay ) Console.WriteLine( "   average " + g.Name + ": " + d + (b ? "" : " (not asked)") ); if( b && d > 0 ) c += wS * (3 + Math.Min( 30, d )); } return c; }
		double _Charts( List<int> O, bool bSay ) { return _Sums( O, bSay ) + _Charts2( O, bSay ); }
		double _Charts2( List<int> O, bool bSay ) {
			if( !bChart ) return 0; double c = 0; if( Full != null ) { var S9 = O.Select( z => K.Items[z] ).ToList(); foreach( XChart x in Full ) { if( bSay ) x.Say = new List<string>(); double b9 = x.Cost( S9, bSay ); c += 1.5 * b9; if( bSay ) { Console.WriteLine( "   charts " + x.Vol + ": " + b9 ); if( Environment.GetEnvironmentVariable( "W7_ALL" ) != null ) foreach( string z in x.Say ) Console.WriteLine( "      " + z ); } } return c; } foreach( LChart h in Lab.Charts ) { var Top = (int[])h.Top.Clone(); var Seen = new bool[h.C.Length]; int bad = 0;
				for( int side = 0; side < 2; side++ ) foreach( int i in O ) { List<int[]> L; if( !h.Of.TryGetValue( K.Items[i], out L ) ) continue; foreach( int[] t in L ) { if( t[2] != side || Seen[t[1]] ) continue; int[] r = h.C[t[1]]; if( t[3] == 1 ) bad += 2; bool ok = true; foreach( int d in h.Under[t[1]] ) if( !Seen[d] ) ok = false; if( ok ) ok = _Place( Top, h.W, h.H, r[2], r[3], _Pl ) && _Pl[0] == r[0] && _Pl[1] == r[1]; if( !ok ) bad++; Seen[t[1]] = true; for( int k = 0; k < r[2]; k++ ) Top[r[0] + k] = Math.Max( Top[r[0] + k], r[1] + r[3] ); } }
				if( bSay && bad > 0 ) Console.WriteLine( "   charts " + h.Vol + ": " + bad ); c += 1.5 * bad; } return c;
		}
		public double Total( List<int> O, bool b, string sWhat ) { double c = cCh = _Charts( O, b ); foreach( Li q in A ) { q.Cost = _Cost( q, O, b ); c += q.Cost; if( b ) Console.WriteLine( "   " + sWhat + " " + q.L.Name + ": " + q.Cost + ", late " + q.FU + ", odd " + q.Odd + (q.Say.Length > 700 ? q.Say.Substring( 0, 700 ) : q.Say) ); } return c; }
		List<int> Move( List<int> O, int from, int len, int to ) {
			int n = O.Count; var B = new bool[n]; for( int i = from; i < from + len; i++ ) B[i] = true;
			if( to < from ) { for( int j = from - 1; j >= to; j-- ) for( int i = j + 1; i < from + len; i++ ) if( B[i] && (K.Reach[O[j]][O[i] >> 6] >> (O[i] & 63) & 1) != 0 ) { B[j] = true; break; } var R = new List<int>( n ); for( int i = 0; i < to; i++ ) R.Add( O[i] ); for( int i = to; i < from + len; i++ ) if( B[i] ) R.Add( O[i] ); for( int i = to; i < from + len; i++ ) if( !B[i] ) R.Add( O[i] ); for( int i = from + len; i < n; i++ ) R.Add( O[i] ); return R; }
			else { for( int j = from + len; j < to; j++ ) for( int i = from; i < j; i++ ) if( B[i] && (K.Reach[O[i]][O[j] >> 6] >> (O[j] & 63) & 1) != 0 ) { B[j] = true; break; } var R = new List<int>( n ); for( int i = 0; i < from; i++ ) R.Add( O[i] ); for( int i = from; i < to; i++ ) if( !B[i] ) R.Add( O[i] ); for( int i = from; i < to; i++ ) if( B[i] ) R.Add( O[i] ); for( int i = to; i < n; i++ ) R.Add( O[i] ); return R; }
		}
		// (each item of the main list standing at a..b put at every place c..d it may have: the best, and all below what it was)
		public void Cross( List<int> Start, int a, int b, int c, int d, string sOut ) {
			var O = Start.Select( z => K.No[z] ).ToList(); Li M = A.First( z => z.L.Name == sMain ); double cur = Total( O, false, "" ), best = cur; var It = (int[])M.It.Clone(); int n = 0; var Said = 0;
			for( int x = a; x <= b; x++ ) for( int y = c; y <= d; y++ ) { if( x == y || x >= M.N || y >= M.N || It[x] == It[y] ) continue; int f = O.IndexOf( It[x] ), t = O.IndexOf( It[y] ); if( t > f ) t++; var N2 = Move( O, f, 1, t ); if( Math.Abs( N2.IndexOf( It[x] ) - t ) > 1 ) continue; n++; double v = _Charts( N2, false ); foreach( Li z in A.OrderBy( z => z == M ? 0 : 1 ) ) { Lim = cur - v; v += _Cost( z, N2, false ); Lim = 1e9; if( v >= cur ) break; } if( v < cur ) { if( Said++ < 20 ) Console.WriteLine( "  item " + K.Items[It[x]] + " " + x + " > " + y + ": " + v ); if( v < best ) { best = v; File.WriteAllLines( sOut, N2.Select( z => K.Items[z] + "\t0" ) ); } } }
			Console.WriteLine( "  " + n + " moves; from " + cur + " to " + best );
		}
		// (two items at once: one from r[0]..r[1] to r[2]..r[3], one from r[4]..r[5] to r[6]..r[7], places in the main list)
		public void Pairs( List<int> Start, int[] r, string sOut, double sec ) {
			var O = Start.Select( z => K.No[z] ).ToList(); Li M = A.First( z => z.L.Name == sMain ); double cur = Total( O, false, "" ), best = cur; var It = (int[])M.It.Clone(); int n = 0, n1 = 0; var W = System.Diagnostics.Stopwatch.StartNew();
			Func<List<int>, int, int, List<int>> Put = ( P, x, y ) => { if( x < 0 || y < 0 || x >= M.N || y >= M.N || It[x] == It[y] ) return null; int f = P.IndexOf( It[x] ), t = P.IndexOf( It[y] ); if( t > f ) t++; if( f == t ) return null; var Q = Move( P, f, 1, t ); int at = Q.IndexOf( It[x] ); return Math.Abs( at - (t > f ? t - 1 : t) ) > 0 ? null : Q; };
			var A1 = new List<Tuple<int,int>>(); for( int x = r[0]; x <= r[1]; x++ ) for( int y = r[2]; y <= r[3]; y++ ) if( Put( O, x, y ) != null ) A1.Add( Tuple.Create( x, y ) ); var A2 = new List<Tuple<int,int>>(); for( int x = r[4]; x <= r[5]; x++ ) for( int y = r[6]; y <= r[7]; y++ ) if( Put( O, x, y ) != null ) A2.Add( Tuple.Create( x, y ) ); A2.Insert( 0, null ); Console.WriteLine( "  " + A1.Count + " first moves, " + (A2.Count - 1) + " second" );
			foreach( var p in A1 ) { var N1 = Put( O, p.Item1, p.Item2 ); n1++; foreach( var q in A2 ) { if( W.Elapsed.TotalSeconds > sec ) break; if( q != null && q.Item1 == p.Item1 ) continue; var N2 = q == null ? N1 : Put( N1, q.Item1, q.Item2 ); if( N2 == null ) continue; n++; double v = 0; foreach( Li z in A.OrderBy( z => z == M ? 0 : 1 ) ) { Lim = best - v; v += _Cost( z, N2, false ); Lim = 1e9; if( v >= best ) break; } if( n % 8000 == 0 ) foreach( Li z in A ) { z.Sim.ClearMemo(); Array.Clear( z.Lc, 0, z.N ); } if( v < best ) { best = v; File.WriteAllLines( sOut, N2.Select( z => K.Items[z] + "\t0" ) ); Console.WriteLine( "  " + v + ": " + K.Items[It[p.Item1]] + " " + p.Item1 + ">" + p.Item2 + (q == null ? "" : ", " + K.Items[It[q.Item1]] + " " + q.Item1 + ">" + q.Item2) ); if( v == 0 ) return; } } }
			Console.WriteLine( "  " + n + " tried, " + n1 + " of the first; from " + cur + " to " + best );
		}
		// (many orders, one a line: what each costs, the least written)
		public void Many( string sFile, string sOut, double fStop ) { int n = 0; double best = 1e9; var H = new SortedDictionary<double,int>(); Li M = A.First( z => z.L.Name == sMain ); foreach( string l in File.ReadLines( sFile ) ) { var S = l.Split( ' ' ).Select( int.Parse ).ToList(); var S2 = Near( S ); var O = S2.Select( z => K.No[z] ).ToList(); if( ++n % 5000 == 0 ) foreach( Li z in A ) { z.Sim.ClearMemo(); if( z.Lc != null ) Array.Clear( z.Lc, 0, z.N ); } double v = 0; foreach( Li z in A.OrderBy( z => z == M ? 0 : 1 ) ) { Lim = Math.Min( best, 60 ) - v; v += _Cost( z, O, false ); Lim = 1e9; if( v >= Math.Min( best, 60 ) ) break; } if( v < best ) { best = v; File.WriteAllLines( sOut, O.Select( z => K.Items[z] + "\t0" ) ); Console.WriteLine( "  line " + n + ": " + v ); if( v <= fStop ) break; } } Console.WriteLine( "  " + n + " orders, least " + best ); }
		public List<int> Near( List<int> S ) { var D = new Dictionary<int,double>(); for( int i = 0; i < S.Count; i++ ) D[S[i]] = i; return K.Topo( null, D ); }
		public void Run( List<int> Start, int seed, double sec, double Heat, string sOut ) {
			var R = new Random( seed ); var O = Start.Select( z => K.No[z] ).ToList(); double cur = Total( O, true, "start" ), best = cur; if( Full != null ) foreach( XChart x in Full ) x.HotKept = x.Hot.ToList(); if( Sums != null ) foreach( XSum g in Sums ) g.Off9 = g.Off; var Best = O; var W = System.Diagnostics.Stopwatch.StartNew(); long tries = 0, took = 0; double tSay = 0; Li M = A.First( z => z.L.Name == sMain ); int nRe = 0, nMemo = 0; int n = O.Count;
			Action Save = () => File.WriteAllLines( sOut, Best.Select( z => K.Items[z] + "\t0" ) );
			while( W.Elapsed.TotalSeconds < sec && best > 0 ) {
				if( ++nMemo % 12000 == 0 ) foreach( Li z in A ) { z.Sim.ClearMemo(); if( z.Lc != null ) Array.Clear( z.Lc, 0, z.N ); }
				double f = W.Elapsed.TotalSeconds / sec, T = Heat * (1 - f) + 0.15; var Wr = A.Where( z => z.Cost > 0 ).ToList(); Li q = Wr.Count > 0 ? (R.Next( 3 ) == 0 ? Wr[R.Next( Wr.Count )] : Wr.Contains( M ) ? M : Wr[R.Next( Wr.Count )]) : M; if( Wr.Count == 0 && Sums != null ) { var Of9 = Sums.Where( g => g.Off9 > 0 && (OnlyS == null || OnlyS.Contains( g.Name )) ).ToList(); if( Of9.Count > 0 ) { string s9 = Of9[R.Next( Of9.Count )].Name + "."; var L9 = A.Where( z => z.L.Name.StartsWith( s9 ) ).ToList(); if( L9.Count > 0 ) q = L9[R.Next( L9.Count )]; } } int from, len = 1, to, kind = R.Next( 10 ); List<int> N2; int Q = q.N;
				List<int> H9 = null; if( Full != null && bChart && R.Next( 3 ) > 0 ) { foreach( XChart x in Full ) if( x.HotKept.Count > 0 && (H9 == null || R.Next( 2 ) == 0) ) H9 = x.HotKept; }
				if( H9 != null ) { from = K.No[H9[R.Next( H9.Count )]]; from = O.IndexOf( from ); if( R.Next( 3 ) == 0 ) len = 1 + R.Next( 8 ); if( from + len > n ) len = n - from; if( R.Next( 2 ) == 0 ) { to = O.IndexOf( K.No[H9[R.Next( H9.Count )]] ) + R.Next( 2 ); } else { int d = R.Next( 2 ) == 0 ? R.Next( 1, 10 ) : R.Next( 1, 200 ); to = R.Next( 2 ) == 0 ? from - d : from + len + d; } to = Math.Max( 0, Math.Min( n, to ) ); if( to >= from && to <= from + len ) continue; N2 = Move( O, from, len, to ); }
				else if( R.Next( 7 ) == 0 ) {
					// (a shift: a few items that can go by themselves over a place looked at)
					N2 = O; int h = (int)((Q - 1) * (.05 + .1 * R.Next( 10 ))), k9 = 1 + R.Next( 18 ), back = R.Next( 50 ); bool up = R.Next( 2 ) == 0;
					for( int t = 0; t < 40 && k9 > 0; t++ ) { int a1 = h + 1 + R.Next( 56 ), b1 = Math.Max( 0, h - back - R.Next( 6 ) ); if( a1 >= Q ) continue; if( !up ) { a1 = Math.Max( 0, h - 1 - R.Next( 56 ) ); b1 = Math.Min( Q - 1, h + back + R.Next( 6 ) ); } int f2 = N2.IndexOf( q.It[a1] ), t2 = O.IndexOf( q.It[b1] ); if( !up ) t2++; if( f2 == t2 || (!up && t2 <= f2) || (up && t2 >= f2) ) continue; var N3 = Move( N2, f2, 1, t2 ); int x9 = N2[f2]; if( up ? N3[t2] != x9 : N3[t2 - 1] != x9 ) continue; N2 = N3; k9--; }
				} else {
					if( kind < 3 && q.HF.Count > 0 ) { int h = R.Next( q.HF.Count ); from = O.IndexOf( q.HF[h] ); int t = Math.Max( 0, Math.Min( Q - 1, q.HT[h] + (R.Next( 3 ) == 0 ? R.Next( -12, 13 ) : R.Next( -2, 3 )) ) ); to = O.IndexOf( q.It[t] ); if( to > from ) to++; if( R.Next( 3 ) == 0 ) len = 1 + R.Next( 6 ); }
					else if( kind < 6 && q.HA.Count > 0 ) { from = O.IndexOf( q.HA[R.Next( q.HA.Count )] ); if( R.Next( 3 ) == 0 ) { from = Math.Max( 0, from - R.Next( 4 ) ); len = 1 + R.Next( 8 ); } int d = R.Next( 3 ) == 0 ? R.Next( 1, 120 ) : R.Next( 1, 15 ); to = R.Next( 2 ) == 0 ? from - d : from + len + d; }
					else { from = kind < 8 ? O.IndexOf( q.It[R.Next( Q )] ) : R.Next( n ); len = R.Next( 2 ) == 0 ? 1 : 1 + R.Next( 45 ); int d = R.Next( 2 ) == 0 ? R.Next( 1, 10 ) : R.Next( 1, 250 ); to = R.Next( 2 ) == 0 ? from - d : from + len + d; }
					if( from < 0 ) continue; if( from + len > n ) len = n - from; to = Math.Max( 0, Math.Min( n, to ) ); if( to >= from && to <= from + len ) continue; N2 = Move( O, from, len, to );
					if( R.Next( 2 ) == 0 ) {
						int d = Math.Abs( to - from ), nIt = O[from], a9 = N2.IndexOf( nIt ); bool up = to < from; int want = up ? from - a9 : a9 - from; if( R.Next( 4 ) == 0 ) want = 1 + R.Next( Math.Max( 1, want ) );
						for( int t = 0; t < 12 && want > 0; t++ ) { int L2 = R.Next( 2 ) == 0 ? 1 : 1 + R.Next( Math.Min( want, 12 ) ); int now = N2.IndexOf( nIt ); int f2, t2; if( up ) { f2 = now + 1 + d / 2 + R.Next( 70 ); if( f2 + L2 > n ) continue; t2 = Math.Max( 0, now - R.Next( 4 ) ); } else { f2 = now - 1 - d / 2 - R.Next( 70 ); if( f2 < 0 || f2 + L2 > now ) continue; t2 = Math.Min( n, now + 1 + R.Next( 4 ) ); } var N3 = Move( N2, f2, L2, t2 ); int go = Math.Abs( N3.IndexOf( nIt ) - now ); if( go == 0 || go > want + 2 ) continue; N2 = N3; want -= go; }
					}
				}
				tries++; double lim = cur - T * Math.Log( 1 - R.NextDouble() ); int lo = 0; while( lo < n && O[lo] == N2[lo] ) lo++; if( lo == n ) continue; int hi = n - 1; while( O[hi] == N2[hi] ) hi--;
				double fSm = _Sums( N2, false ); if( fSm > lim ) continue; if( Sums != null && Wr.Count == 0 && fSm > 0 && fSm >= cur && R.Next( 40 ) != 0 ) continue;		// (the sums first, they cost next to nothing; one that does not better them is worth the charts and lists only now and then)
				var Keep = new List<Li>(); double h9 = fSm + _Charts2( N2, false ), c = h9; foreach( Li z in A ) { int m = 0; for( int i = lo; i <= hi && m < 2; i++ ) if( z.Of[N2[i]] != null ) m++; if( m >= 2 ) Keep.Add( z ); else c += z.Cost; } if( c > lim ) continue;
				var Bk = new List<Tuple<Li,double,int[],int[],int[],int[],int>>(); bool ok = true;
				foreach( Li z in Keep.OrderBy( z => z.Cost > 0 ? 0 : z.N ) ) { Bk.Add( Tuple.Create( z, z.Cost, z.HF.ToArray(), z.HT.ToArray(), z.HA.ToArray(), (int[])z.It.Clone(), z.Odd * 1000 + z.FU ) ); Lim = lim - c; z.Cost = _Cost( z, N2, false ); Lim = 1e9; c += z.Cost; if( c > lim ) { ok = false; break; } }
				if( ok ) { cCh = h9; O = N2; cur = c; took++; if( Sums != null ) { var S7 = O.Select( z => K.Items[z] ).ToList(); foreach( XSum g in Sums ) g.Off9 = g.Cost( S7 ); } if( Full != null && bChart && took % 8 == 0 ) { var S8 = O.Select( z => K.Items[z] ).ToList(); foreach( XChart x in Full ) { x.Say = new List<string>(); x.Cost( S8, true ); x.HotKept = x.Hot.ToList(); } } if( cur < best ) { best = cur; Best = O; Save(); } }
				else foreach( var h in Bk ) { Li z = h.Item1; z.Cost = h.Item2; z.HF.Clear(); z.HF.AddRange( h.Item3 ); z.HT.Clear(); z.HT.AddRange( h.Item4 ); z.HA.Clear(); z.HA.AddRange( h.Item5 ); z.It = h.Item6; z.Odd = h.Item7 / 1000; z.FU = h.Item7 % 1000; }
				if( W.Elapsed.TotalSeconds > tSay ) { tSay += sec / 12; Console.WriteLine( "  " + (int)W.Elapsed.TotalSeconds + " s: " + tries + " tries, " + took + " took, now " + cur + ", best " + best + ", main odd " + M.Odd + " late " + M.FU ); }
				if( cur > best + 25 * Heat ) { O = Best; cur = Total( O, false, "" ); nRe++; }
			}
			Save(); Total( Best, true, "best" ); Console.WriteLine( "  best " + best + " after " + tries + " tries, " + (int)W.Elapsed.TotalSeconds + " s, back to best " + nRe + " times" );
		}
	}
}
