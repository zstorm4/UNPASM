using System; using System.Collections.Generic; using System.IO; using System.Linq;
namespace Unpasm {
	// annealing over the kind's order: links held by every move, each list's rounds run to the end, an odd round paid for and mended (the best right start committed) so that later rounds count too
	class XFit {
		class Li { public LList L; public Tgt T; public ulong[][] Bf; public ulong[] Have; public double Cost; public int[][] Of; public string Say = ""; public List<int> HotFrom = new List<int>(), HotTo = new List<int>(), HotAway = new List<int>(); public int Odd, FU; public object[] Lc; public List<int[]> Need = new List<int[]>(); public bool[] In; public SExp[] Lx; public int[] Pos; }
		List<LList> Ls; Links K; List<Li> A = new List<Li>(); int[][] PairsOf; string sMain; public static double wFU = 3;
		public XFit( List<LList> ls, string sm, string sPairs ) {
			Ls = ls; sMain = sm; K = new Links( ls ); if( !K.Close() ) throw new Exception( "circle" ); PairsOf = sPairs.Split( ',' ).Where( z => z != "" ).Select( z => z.Split( '+' ).Select( int.Parse ).ToArray() ).ToArray();
			foreach( LList l in ls ) if( l.P.Count >= 12 ) { var q = new Li { L = l, T = new Tgt( l ) }; int W = (l.nList >> 6) + 1; q.Bf = new ulong[l.nList][]; for( int i = 0; i < l.nList; i++ ) { q.Bf[i] = new ulong[W]; foreach( int b in q.T.Before[i] ) q.Bf[i][b >> 6] |= 1UL << (b & 63); } q.Have = new ulong[W]; q.Of = new int[K.n][]; for( int f = 0; f < l.P.Count; f++ ) { int i = K.No[l.Item[f]]; q.Of[i] = (q.Of[i] ?? new int[0]).Concat( new[] { f } ).ToArray(); } A.Add( q ); q.In = new bool[l.P.Count]; string nd = Environment.GetEnvironmentVariable( "NEED" ); if( nd != null && nd.StartsWith( l.Name + ":" ) ) q.Need = nd.Split( ':' )[1].Split( ',' ).Select( z => z.Split( '>' ).Select( int.Parse ).ToArray() ).ToList(); }
		}
		int _Shape( Li q, SExp x ) {
			if( x.Shape != 0 ) return x.Shape; nShape++; wF.Start(); int r = q.T.Fits( x ); wF.Stop(); x.Shape = r < 0 ? -1 : 1; if( r >= 0 ) { var S = new List<int>(); foreach( SPiece p in q.T.Sim.Pieces( x ) ) if( p.Count < 12 ) for( int g = 0; g < p.G.Length; g++ ) { if( p.G[g] < 0 ) g += 2; else S.Add( p.G[g] ); } x.Seq = S.ToArray(); if( q.Need.Count > 0 ) { x.Need = q.Need.Where( z => x.F.Any( u => u == z[1] ) && !x.F.Any( u => u == z[0] ) ).Select( z => z[0] ).ToArray(); if( x.Need.Length == 0 ) x.Need = null; } if( q.L.Name == sMain ) foreach( var p in PairsOf ) if( x.F.Any( u => u == p[0] ) != x.F.Any( u => u == p[1] ) ) x.Shape = -1; }
			return x.Shape;
		}
		string _Miss( Li q, SExp x ) { if( x.Seq == null ) return q.T.Why; var H = new HashSet<int>( Enumerable.Range( 0, q.L.nList ).Where( i => (q.Have[i >> 6] >> (i & 63) & 1) != 0 ) ); foreach( int f in x.Seq ) { var m = q.T.Before[f].Where( b => !H.Contains( b ) ).ToList(); if( m.Count > 0 ) return "L" + f + " needs L" + string.Join( " L", m ); H.Add( f ); } return "ok"; }
		ulong[] _Now = new ulong[64];
		bool _Fit( Li q, SExp x ) { if( x.Shape < 0 || _Shape( q, x ) < 0 ) return false; if( x.Need != null ) foreach( int z in x.Need ) if( !q.In[z] ) return false; int W = q.Have.Length; if( x.Seq.Length > 0 ) { ulong[] b0 = q.Bf[x.Seq[0]]; for( int w = 0; w < W; w++ ) if( (b0[w] & ~q.Have[w]) != 0 ) return false; } Array.Copy( q.Have, _Now, W ); foreach( int f in x.Seq ) { ulong[] b = q.Bf[f]; for( int w = 0; w < W; w++ ) if( (b[w] & ~_Now[w]) != 0 ) return false; _Now[f >> 6] |= 1UL << (f & 63); } return true; }
		public double Lim = 1e9; static System.Diagnostics.Stopwatch wF = new System.Diagnostics.Stopwatch(), wS = new System.Diagnostics.Stopwatch(), wC = new System.Diagnostics.Stopwatch(), wM = new System.Diagnostics.Stopwatch(), wI = new System.Diagnostics.Stopwatch(); static long nShape, nScan;
		double _Cost( Li q, List<int> O, bool bSay ) {
			LList l = q.L; int N = l.P.Count; var P = new List<int[]>( N ); var It = q.Pos ?? (q.Pos = new int[N]); int n = 0;
			foreach( int i in O ) if( q.Of[i] != null ) foreach( int f in q.Of[i] ) { It[n++] = i; P.Add( l.P[f] ); }
			q.HotFrom.Clear(); q.HotTo.Clear(); q.HotAway.Clear(); q.Odd = 0; double c = 0;
			{ int last = -1; int bad = 0; var S = new HashSet<int>(); for( int f = 0; f < N; f++ ) foreach( int v in P[f] ) if( v >= l.nLo && S.Add( v ) ) { { if( v < last ) { bad++; int g = 0; while( g < f && !P[g].Any( z => z > v ) ) g++; for( int h = 0; h < N; h++ ) if( Array.IndexOf( P[h], v ) >= 0 ) { q.HotFrom.Add( It[h] ); q.HotTo.Add( g ); } } else last = v; } } q.FU = bad; c += wFU * bad; if( c > Lim ) return c; }
			wI.Start(); q.T.Init( P ); wI.Stop(); StripSim M = q.T.Sim; Array.Clear( q.Have, 0, q.Have.Length ); Array.Clear( q.In, 0, N ); int nIn = 0, nR = 0; string s = "";
			while( nIn < N ) {
				M.Round(); SExp w = M.RoundWon; if( w == null ) break; int at = M.RoundWonAt;
				if( !_Fit( q, w ) ) {
					q.Odd++; int k = 0, bf = -1; SExp bx = null; double pen = 2; var Hd = new List<KeyValuePair<int,SExp>>(); foreach( int f in M.RoundFaces ) if( f >= 0 ) Hd.Add( new KeyValuePair<int,SExp>( f, M.RoundOf[k++] ) );
					foreach( var h in Hd ) if( _Fit( q, h.Value ) && (bx == null || h.Value.Val > bx.Val) ) { bx = h.Value; bf = h.Key; }
					if( bx != null ) foreach( var h in Hd ) if( h.Value.Val >= bx.Val && h.Key != bf ) { pen += .5; if( !_Fit( q, h.Value ) ) q.HotAway.Add( It[h.Key] ); }
					if( q.Lc == null ) { q.Lc = new object[N]; q.Lx = new SExp[N]; } if( q.Odd == 1 ) Array.Clear( q.Lc, 0, N );
					if( bx != null && q.Odd < 8 ) for( int f = 0; f < N; f++ ) if( M.StripId[f] < 0 ) { SExp x; object co = M.CompOf( f ); if( q.Lc[f] == co ) x = q.Lx[f]; else { int j; x = M.BestExperiment( f, out j ); q.Lc[f] = co; q.Lx[f] = x; } if( x.Val >= w.Val && _Fit( q, x ) ) { q.HotFrom.Add( It[f] ); q.HotTo.Add( M.RoundStarts[(f + nR) % M.RoundStartCount] ); } }
					wS.Start();  if( bx == null ) { nScan++; pen = 4; for( int f = 0; f < N; f++ ) if( M.StripId[f] < 0 ) { SExp x; object co = M.CompOf( f ); if( q.Lc[f] == co ) x = q.Lx[f]; else { int j; x = M.BestExperiment( f, out j ); q.Lc[f] = co; q.Lx[f] = x; } if( (x.Val >= w.Val && (((f * 7 + nR) & 3) == 0)) || bx == null || x.Val > bx.Val ) if( _Fit( q, x ) ) { if( x.Val >= w.Val ) { q.HotFrom.Add( It[f] ); q.HotTo.Add( M.RoundStarts[(f + nR) % M.RoundStartCount] ); } if( bx == null || x.Val > bx.Val ) { bx = x; bf = f; } } } if( bx != null && bx.Val < w.Val ) pen += .5 * Hd.Count( h => h.Value.Val > bx.Val ); foreach( var h in Hd ) q.HotAway.Add( It[h.Key] ); }
					wS.Stop(); if( bSay ) s += " r" + nR + "(" + nIn + " in):" + pen + (bx == null ? " DEAD" : " " + bx.Val.ToString( "0.#" ) + "<" + w.Val.ToString( "0.#" ) + (Environment.GetEnvironmentVariable( "DET" ) == null ? "" : "\n        won " + XWhole.Say( w ) + "\n        shape " + _Shape( q, w ) + " " + _Miss( q, w ) + "\n        ours " + XWhole.Say( bx )));
					if( bx == null ) { c += 30 + (N - nIn) * 1.5; break; } c += pen * (nIn < N / 2 ? 1.5 : 1); if( c > Lim ) return c; w = bx; at = bf;
				}
				foreach( int f in w.Seq ) q.Have[f >> 6] |= 1UL << (f & 63); foreach( ushort u in w.F ) if( u != 0xffff ) { nIn++; q.In[u] = true; } M.CommitAt( at, w ); nR++;
			}
			if( q.Odd == 0 ) { M.Finish(); int k = 0, n9 = q.T.Strip.Count; while( k < n9 && k < M.OutStrips.Count && _First( M.OutStrips[k] ) == q.T.Strip[k][0] ) k++; if( k < n9 ) { c += 2 + .5 * (n9 - k); if( bSay ) s += " strips in turn " + k + " of " + n9; } int k2 = 0; while( k2 < l.nList && q.T.Id[M.OutList[k2]] == k2 ) k2++; if( k2 < l.nList ) { c += 3; if( bSay ) s += " list in turn " + k2 + " of " + l.nList; } }
			q.Say = s; return c;
		}
		static ulong _First( int[] I ) { for( int t = 0; t + 2 < I.Length; t++ ) { int a = I[t], b = I[t + 1], c = I[t + 2]; if( a == b || b == c || a == c ) continue; return Lab.K( (t & 1) == 0 ? new[] { a, b, c } : new[] { b, a, c } ); } return 0; }
		int[][] CTop; int[] _Pl = new int[2];
		static bool _Place( int[] Top, int W, int H, int w, int h, int[] R ) { int nAt = -1, nLow = H; for( int x = 0; x + w <= W; x++ ) { int n = 0; bool ok = true; for( int k = 0; k < w; k++ ) { if( Top[x + k] >= nLow ) { ok = false; x += k; break; } if( Top[x + k] > n ) n = Top[x + k]; } if( ok ) { nAt = x; nLow = n; } } R[0] = nAt; R[1] = nLow; return nAt >= 0 && nLow + h <= H; }
		public double cCh; public bool[] ChBad;
		double _Charts( List<int> O, bool bSay ) {
			double c = 0; foreach( LChart h in Lab.Charts ) {
				var Top = (int[])h.Top.Clone(); var Seen = new bool[h.C.Length]; int bad = 0;
				for( int side = 0; side < 2; side++ ) foreach( int i in O ) { List<int[]> L; if( !h.Of.TryGetValue( K.Items[i], out L ) ) continue; foreach( int[] t in L ) { if( t[2] != side || Seen[t[1]] ) continue; int[] r = h.C[t[1]]; if( t[3] == 1 ) bad += 2; bool ok = true; foreach( int d in h.Under[t[1]] ) if( !Seen[d] ) ok = false; if( ok ) ok = _Place( Top, h.W, h.H, r[2], r[3], _Pl ) && _Pl[0] == r[0] && _Pl[1] == r[1]; if( !ok ) bad++; Seen[t[1]] = true; for( int k = 0; k < r[2]; k++ ) Top[r[0] + k] = Math.Max( Top[r[0] + k], r[1] + r[3] ); } }
				if( bSay && bad > 0 ) Console.WriteLine( "   charts " + h.Vol + ": " + bad ); c += 1.5 * bad;
			} return c;
		}
		public double Total( List<int> O, bool b, string sWhat ) { double c = cCh = _Charts( O, b ); foreach( Li q in A ) { q.Cost = _Cost( q, O, b ); c += q.Cost; if( b ) Console.WriteLine( "   " + sWhat + " " + q.L.Name + ": " + q.Cost + ", first uses late " + q.FU + ", odd rounds " + q.Odd + (q.Say.Length > 900 ? q.Say.Substring( 0, 900 ) : q.Say) ); } return c; }
		// items to another place, what must stand before (after) them on the way going with them
		List<int> Move( List<int> O, int from, int len, int to ) {
			int n = O.Count; var B = new bool[n]; for( int i = from; i < from + len; i++ ) B[i] = true;
			if( to < from ) { for( int j = from - 1; j >= to; j-- ) for( int i = j + 1; i < from + len; i++ ) if( B[i] && (K.Reach[O[j]][O[i] >> 6] >> (O[i] & 63) & 1) != 0 ) { B[j] = true; break; } var R = new List<int>( n ); for( int i = 0; i < to; i++ ) R.Add( O[i] ); for( int i = to; i < from + len; i++ ) if( B[i] ) R.Add( O[i] ); for( int i = to; i < from + len; i++ ) if( !B[i] ) R.Add( O[i] ); for( int i = from + len; i < n; i++ ) R.Add( O[i] ); return R; }
			else { for( int j = from + len; j < to; j++ ) for( int i = from; i < j; i++ ) if( B[i] && (K.Reach[O[i]][O[j] >> 6] >> (O[j] & 63) & 1) != 0 ) { B[j] = true; break; } var R = new List<int>( n ); for( int i = 0; i < from; i++ ) R.Add( O[i] ); for( int i = from; i < to; i++ ) if( !B[i] ) R.Add( O[i] ); for( int i = from; i < to; i++ ) if( B[i] ) R.Add( O[i] ); for( int i = to; i < n; i++ ) R.Add( O[i] ); return R; }
		}
		public void Run( List<int> Start, int seed, double sec, double Heat, string sOut ) {
			var R = new Random( seed ); var O = Start.Select( z => K.No[z] ).ToList(); double cur = Total( O, true, "start" ), best = cur; var Best = O; var W = System.Diagnostics.Stopwatch.StartNew(); long tries = 0, took = 0; double tSay = 0; Li M = A.First( z => z.L.Name == sMain ); int nRe = 0;
			Action Save = () => File.WriteAllLines( sOut, Best.Select( z => K.Items[z] + "\t0" ) );
			while( W.Elapsed.TotalSeconds < sec && best > 0 ) {
				if( tries % 15000 == 14999 ) foreach( Li z in A ) { z.T.Sim.ClearMemo(); if( z.Lc != null ) Array.Clear( z.Lc, 0, z.Lc.Length ); }
				double f = W.Elapsed.TotalSeconds / sec, T = Heat * (1 - f) + 0.15; int n = O.Count;
				var Wr = A.Where( z => z.Cost > 0 ).ToList(); Li q = (M.Cost == 0 || R.Next( 4 ) == 0) && Wr.Count > 0 ? Wr[R.Next( Wr.Count )] : M; int from, len = 1, to; int kind = R.Next( 10 );
				if( kind < 3 && q.HotFrom.Count > 0 ) { int h = R.Next( q.HotFrom.Count ); from = O.IndexOf( q.HotFrom[h] ); int t = Math.Max( 0, Math.Min( q.L.P.Count - 1, q.HotTo[h] + (R.Next( 3 ) == 0 ? R.Next( -12, 13 ) : R.Next( -2, 3 )) ) ); to = O.IndexOf( q.Pos[t] ); if( to > from ) to++; if( R.Next( 3 ) == 0 ) len = 1 + R.Next( 6 ); }
				else if( kind < 6 && q.HotAway.Count > 0 ) { from = O.IndexOf( q.HotAway[R.Next( q.HotAway.Count )] ); if( R.Next( 3 ) == 0 ) { from = Math.Max( 0, from - R.Next( 4 ) ); len = 1 + R.Next( 8 ); } int d = R.Next( 3 ) == 0 ? R.Next( 1, 120 ) : R.Next( 1, 15 ); to = R.Next( 2 ) == 0 ? from - d : from + len + d; }
				else if( kind < 7 ) {
					// (an item that can stand by itself at a place looked at, or just past it: a shield, or one out of the way)
					int N0 = q.L.P.Count, g = R.Next( 11 ), h = g == 10 ? R.Next( N0 ) : (int)((N0 - 1) * (.05 + .1 * g)); h = Math.Max( 0, Math.Min( N0 - 1, h + R.Next( -2, 6 ) ) ); to = O.IndexOf( q.Pos[h] ); from = -1;
					for( int t = 0; t < 60 && from < 0; t++ ) { int x = R.Next( n ); if( x == to || q.Of[O[x]] == null ) continue; bool ok9 = true; if( x < to ) { for( int i = x + 1; i < to && ok9; i++ ) if( (K.Reach[O[x]][O[i] >> 6] >> (O[i] & 63) & 1) != 0 ) ok9 = false; } else for( int i = to; i < x && ok9; i++ ) if( (K.Reach[O[i]][O[x] >> 6] >> (O[x] & 63) & 1) != 0 ) ok9 = false; if( ok9 ) from = x; }
				}
				else { from = R.Next( n ); len = R.Next( 2 ) == 0 ? 1 : 1 + R.Next( 25 ); int d = R.Next( 2 ) == 0 ? R.Next( 1, 10 ) : R.Next( 1, 150 ); to = R.Next( 2 ) == 0 ? from - d : from + len + d; }
				if( from < 0 ) continue; if( from + len > n ) len = n - from; to = Math.Max( 0, Math.Min( n, to ) ); if( to >= from && to <= from + len ) continue;
				wM.Start(); var N2 = Move( O, from, len, to );
				if( R.Next( 6 ) == 0 ) {
					// (a shift: a few items that can go by themselves from after a place looked at to before it, or the other way)
					N2 = O; int N0 = q.L.P.Count, h = (int)((N0 - 1) * (.05 + .1 * R.Next( 10 ))), k9 = 1 + R.Next( 18 ), back = R.Next( 50 ); bool up = R.Next( 2 ) == 0;
					for( int t = 0; t < 40 && k9 > 0; t++ ) {
						int a1 = h + 1 + R.Next( 56 ), b1 = Math.Max( 0, h - back - R.Next( 6 ) ); if( a1 >= N0 ) continue; if( !up ) { int z9 = a1; a1 = Math.Max( 0, h - 1 - R.Next( 56 ) ); b1 = Math.Min( N0 - 1, h + back + R.Next( 6 ) ); }
						int f2 = N2.IndexOf( q.Pos[a1] ), t2 = O.IndexOf( q.Pos[b1] ); if( !up ) t2++; if( f2 == t2 || (!up && t2 <= f2) || (up && t2 >= f2) ) continue; var N3 = Move( N2, f2, 1, t2 ); int x9 = N2[f2]; if( up ? N3[t2] != x9 : N3[t2 - 1] != x9 ) continue; N2 = N3; k9--;
					}
				} else
				// (what was moved over a place looked at made up for: as many others the other way, from near by, so that what stands there stays)
				if( R.Next( 2 ) == 0 ) {
					int d = Math.Abs( to - from ), nIt = O[from], a9 = N2.IndexOf( nIt ); bool up = to < from; int want = up ? from - a9 : a9 - from; if( R.Next( 4 ) == 0 ) want = 1 + R.Next( Math.Max( 1, want ) );
					for( int t = 0; t < 12 && want > 0; t++ ) {
						int L2 = R.Next( 2 ) == 0 ? 1 : 1 + R.Next( Math.Min( want, 12 ) ); int now = N2.IndexOf( nIt ); int f2, t2;
						if( up ) { f2 = now + 1 + d / 2 + R.Next( 70 ); if( f2 + L2 > n ) continue; t2 = Math.Max( 0, now - R.Next( 4 ) ); } else { f2 = now - 1 - d / 2 - R.Next( 70 ); if( f2 < 0 || f2 + L2 > now ) continue; t2 = Math.Min( n, now + 1 + R.Next( 4 ) ); }
						var N3 = Move( N2, f2, L2, t2 ); int go = Math.Abs( N3.IndexOf( nIt ) - now ); if( go == 0 || go > want + 2 ) continue; N2 = N3; want -= go;
					}
				}
				wM.Stop(); tries++; double lim = cur - T * Math.Log( 1 - R.NextDouble() ); int lo = 0; while( lo < n && O[lo] == N2[lo] ) lo++; if( lo == n ) continue; int hi = n - 1; while( O[hi] == N2[hi] ) hi--;
				// (only lists whose items were moved about)
				var Keep = new List<Li>(); double h9 = _Charts( N2, false ), c = h9; if( c > lim ) continue; foreach( Li z in A ) { int m = 0; for( int i = lo; i <= hi && m < 2; i++ ) if( z.Of[N2[i]] != null ) m++; if( m >= 2 ) Keep.Add( z ); else c += z.Cost; }
				var HF = new List<Tuple<Li,double,List<int>,List<int>,List<int>,int[],int>>(); bool ok = true;
				foreach( Li z in Keep.OrderBy( z => z.L.P.Count ) ) { HF.Add( Tuple.Create( z, z.Cost, z.HotFrom.ToList(), z.HotTo.ToList(), z.HotAway.ToList(), (int[])z.Pos.Clone(), z.Odd * 1000 + z.FU ) ); Lim = lim - c; z.Cost = _Cost( z, N2, false ); Lim = 1e9; c += z.Cost; if( c > lim ) { ok = false; break; } }
				if( ok ) { cCh = h9; O = N2; cur = c; took++; if( cur < best ) { best = cur; Best = O; Save(); } } else foreach( var h in HF ) { h.Item1.Cost = h.Item2; h.Item1.HotFrom = h.Item3; h.Item1.HotTo = h.Item4; h.Item1.HotAway = h.Item5; h.Item1.Pos = h.Item6; h.Item1.Odd = h.Item7 / 1000; h.Item1.FU = h.Item7 % 1000; }
				if( W.Elapsed.TotalSeconds > tSay ) { tSay += sec / 12; Console.WriteLine( "  " + (int)W.Elapsed.TotalSeconds + " s: " + tries + " tries, " + took + " took, heat " + T.ToString( "0.00" ) + ", now " + cur + ", best " + best + ", main odd " + M.Odd + " late " + M.FU ); }
				if( cur > best + 25 * Heat ) { O = Best; cur = Total( O, false, "" ); nRe++; }
			}
			Save(); Console.WriteLine( "  ms: shapes " + wF.ElapsedMilliseconds + " (" + nShape + "), scans " + wS.ElapsedMilliseconds + " (" + nScan + "), moves " + wM.ElapsedMilliseconds + ", init " + wI.ElapsedMilliseconds + ", misses " + M.T.Sim.Misses + " hits " + M.T.Sim.Hits ); Total( Best, true, "best" ); Console.WriteLine( "  best " + best + " after " + tries + " tries, " + (int)W.Elapsed.TotalSeconds + " s, back to best " + nRe + " times" );
		}
		public List<int> Near( List<int> S ) { var D = new Dictionary<int,double>(); for( int i = 0; i < S.Count; i++ ) D[S[i]] = i; return K.Topo( null, D ); }
		public List<int> Rand( int seed ) { return K.Topo( new Random( seed ), null ); }
	}
}
