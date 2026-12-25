		// The volumes' keys asked of the lists themselves: a kind that ends p0 triangles before the world's end laid out triangle by triangle, each in every list it is
		// in as that list's vertices and packets let it come next, none later than the keys of the volumes it touches allow, and at a key's own place one that
		// touches all its volumes; then the lists put to the stripper and the charts.  True: done, the lists and the volumes' orders are so...
		static bool _Schedule( World x, List<Mat> Ms, List<LJ> Ls, Links Lk, Dictionary<int, int> Par, Dictionary<int, Cut3> Cu, Dictionary<int, long> Far, Touch Tch, long p0, Dictionary<int, int> OffOf, Dictionary<int, float[]> Corner, int nTries, string sWorld, bool bSay ) {
			var Mine = Ms.SelectMany( m => m.Mine ).Distinct().ToList(); if( Mine.Any( a => a.Strip && !a.Right ) ) return false; bool bTwo = Ms[0].Two; if( bTwo ) return false;
			// (nodes: whole triangles by T index, cut ones by -1 - parent; what each is in each list from each corner)
			var Nodes = new List<long>(); var IdxOf = new Dictionary<long, int>(); var Rl = new Dictionary<LJ, Rule>(); var ListAt = Mine.Select( ( a, i ) => new { a, i } ).ToDictionary( q => q.a, q => q.i ); s_Open = null; foreach( LJ a in Mine ) { s_Open = null; Rl[a] = new Rule( a, a.L.In.ToArray() ); }
			var Opt = new List<List<List<Tuple<int, int, int>>>>(); var Hit = new List<HashSet<int>>(); var Was = new List<int>();		// (node: options: pieces (list, k, turn))
			var KOf = new Dictionary<int, Tuple<LJ, int>>(); foreach( LJ a in Mine ) for( int k = 0; k < a.T.Count; k++ ) if( a.T[k] >= 0 ) KOf[a.T[k]] = Tuple.Create( a, k ); var AtOf = Mine.ToDictionary( a => a, a => { int[] an = new int[a.K.Count]; for( int z = 0; z < a.K.Count; z++ ) an[a.K[z]] = z; return an; } );
			foreach( int i in KOf.Keys.OrderBy( i => i ) ) {
				int p; Cut3 c = null; bool bCut = Par.TryGetValue( i, out p ) && Cu.TryGetValue( p, out c ); long nd = bCut ? -1L - p : i; if( IdxOf.ContainsKey( nd ) ) continue; IdxOf[nd] = Nodes.Count; Nodes.Add( nd ); var O = new List<List<Tuple<int, int, int>>>(); var h = KOf[i];
				if( bCut ) { for( int r = 0; r < 3; r++ ) { if( c.I[r] == null ) continue; var L = new List<Tuple<int, int, int>>(); bool bOk = true; for( int z = 0; z < c.I[r].Length; z++ ) { Tuple<LJ, int> q; if( !KOf.TryGetValue( c.I[r][z], out q ) ) { bOk = false; break; } int nFix = q.Item1.Strip ? Rl[q.Item1].Fix[q.Item2] : -1; if( nFix >= 0 && nFix != c.R[r][z] ) { bOk = false; break; } L.Add( Tuple.Create( ListAt[q.Item1], q.Item2, c.R[r][z] ) ); } if( bOk ) O.Add( L ); } float[] v = Corner[p]; Hit.Add( Tch.Of( new Vec3( v[0], v[1], v[2] ), new Vec3( v[3], v[4], v[5] ), new Vec3( v[6], v[7], v[8] ) ) ); }
				else { for( int r = 0; r < 3; r++ ) if( !h.Item1.Strip ? r == 0 : (Rl[h.Item1].Fix[h.Item2] < 0 || Rl[h.Item1].Fix[h.Item2] == r) ) O.Add( new List<Tuple<int, int, int>> { Tuple.Create( ListAt[h.Item1], h.Item2, r ) } ); float[] v = x.T[i].P; Hit.Add( Tch.Of( new Vec3( v[0], v[1], v[2] ), new Vec3( v[3], v[4], v[5] ), new Vec3( v[6], v[7], v[8] ) ) ); }
				if( O.Count == 0 ) return false; Opt.Add( O ); Was.Add( AtOf[h.Item1][h.Item2] );
			}
			int N = Nodes.Count; long[] Due = Hit.Select( h => { long m = 0; foreach( int v in h ) { long f; if( Far.TryGetValue( v, out f ) ) m = Math.Max( m, f ); } return N - 1 - Math.Max( 0, m - p0 ); } ).ToArray();
			var Must = new Dictionary<int, List<int>>(); foreach( var kv in Far ) if( kv.Value >= p0 && kv.Value < p0 + N ) { int nAt = (int)(N - 1 - (kv.Value - p0)); List<int> l; if( !Must.TryGetValue( nAt, out l ) ) Must[nAt] = l = new List<int>(); l.Add( kv.Key ); }
			foreach( var kv in Must ) if( Due.Count( d => d <= kv.Key ) > kv.Key + 1 ) { if( bSay ) Console.WriteLine( "      by the keys: {0} triangles would have to lie in the first {1} places", Due.Count( d => d <= kv.Key ), kv.Key + 1 ); return false; }
			var Rng = new Random( 17 ); int nDeep = 0, nLaid = 0, nRight = 0; var PkOf = Mine.Select( a => { var d = new Dictionary<int, List<int>>(); if( a.Strip ) for( int k = 0; k < a.K.Count; k++ ) if( Rl[a].Pk[k] >= 0 ) { List<int> l; if( !d.TryGetValue( Rl[a].Pk[k], out l ) ) d[Rl[a].Pk[k]] = l = new List<int>(); l.Add( k ); } foreach( var l in d.Values ) l.Sort( ( q, r ) => Rl[Mine[ListAt[a]]].At[q].CompareTo( Rl[a].At[r] ) ); return d; } ).ToList();
			for( int nTry = 0; nTry < nTries; nTry++ ) {
				int[] anNext = new int[Mine.Count]; var Done = Mine.Select( a => new bool[a.K.Count] ).ToArray(); var OutK = Mine.Select( a => new List<int>() ).ToArray(); var OutR = Mine.Select( a => new List<int>() ).ToArray(); double fN = nTry == 0 ? 0 : Math.Pow( 2, Rng.Next( 8 ) );
				double[] Key = Enumerable.Range( 0, N ).Select( n => Was[n] + fN * Rng.NextDouble() ).ToArray(); var Left = Enumerable.Range( 0, N ).OrderBy( n => Due[n] ).ThenBy( n => Key[n] ).ToList(); var Out = new List<int>();
				Func<int, int, bool, bool> Can = ( n, o, bPut ) => {
					foreach( var g in Opt[n][o].GroupBy( q => q.Item1 ) ) {
						LJ a = Mine[g.Key]; int nN = anNext[g.Key]; var In = new HashSet<int>();
						foreach( var q in g ) {
							int k = q.Item2;
							if( !a.Strip ) { int nPos = OutK[g.Key].Count + In.Count; if( nPos >= a.K.Count || a.K[nPos] != k || Array.IndexOf( a.L.In[k], a.P[nPos][0] ) != q.Item3 ) return false; In.Add( k ); continue; }
							Rule Ru = Rl[a]; if( Ru.Pk[k] >= 0 ) foreach( int y in PkOf[g.Key][Ru.Pk[k]] ) { if( y == k ) break; if( !Done[g.Key][y] && !In.Contains( y ) ) return false; }
							for( int e = 0; e < 3; e++ ) { int v = Ru.V[k][(q.Item3 + e) % 3]; if( v > nN ) return false; if( v == nN ) nN++; } In.Add( k );
						}
						if( bPut ) { anNext[g.Key] = nN; foreach( var q in g ) { Done[g.Key][q.Item2] = true; OutK[g.Key].Add( q.Item2 ); OutR[g.Key].Add( q.Item3 ); } }
					}
					return true;
				};
				while( Left.Count > 0 ) {
					int nAt = Out.Count, nPick = -1, nO = 0; List<int> M; bool bMust = Must.TryGetValue( nAt, out M ); if( Due[Left[0]] < nAt ) break;
					int nKey = Must.Keys.Where( q => q >= nAt ).DefaultIfEmpty( -1 ).Min(); int nKept = -1; if( !bMust && nKey >= 0 ) { var F = Left.Where( n => Due[n] == nKey && Must[nKey].All( v => Hit[n].Contains( v ) ) ).ToList(); if( F.Count == 1 ) nKept = F[0]; }
					for( int z = 0; z < Left.Count && nPick < 0; z++ ) { int n = Left[z]; if( n == nKept || (bMust && !M.All( v => Hit[n].Contains( v ) )) ) continue; int o0 = Rng.Next( Opt[n].Count ); for( int o = 0; o < Opt[n].Count && nPick < 0; o++ ) if( Can( n, (o0 + o) % Opt[n].Count, false ) ) { nPick = z; nO = (o0 + o) % Opt[n].Count; } }
					if( nPick < 0 ) break; Can( Left[nPick], nO, true ); Out.Add( Left[nPick] ); Left.RemoveAt( nPick );
				}
				nDeep = Math.Max( nDeep, Out.Count ); if( Left.Count > 0 ) continue; nLaid++;
				var Keep = Mine.ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); var KeepM = Ms.Select( m => new { m, m.M, m.Forced, m.BackForced, m.End, m.Hot, m.Prio } ).ToList(); bool bGood = true;
				for( int l = 0; l < Mine.Count && bGood; l++ ) { LJ a = Mine[l]; if( !a.Strip ) continue; var P = OutK[l].Select( ( k, z ) => { int[] t = a.L.In[k]; int r = OutR[l][z]; return new[] { t[r], t[(r + 1) % 3], t[(r + 2) % 3] }; } ).ToList(); if( _Wrong( a, P, true ) != 0 ) bGood = false; else { a.P = P; a.K = OutK[l]; } }
				if( bGood ) {
					nRight++; var RankN = new Dictionary<long, int>(); for( int z = 0; z < Out.Count; z++ ) RankN[Nodes[Out[z]]] = z;
					foreach( Mat m in Ms ) { int nF = m.Forced + m.BackForced; m.Prio = Enumerable.Range( 0, m.Tris ).Select( i => { int p, r; return RankN.TryGetValue( Par.TryGetValue( m.First + i, out p ) && Cu.ContainsKey( p ) ? -1L - p : m.First + i, out r ) ? r : N + i; } ).ToArray(); if( !m.Run() || m.Forced + m.BackForced > nF ) bGood = false; Lk.Put( m ); for( int k = 1; k < m.Tris && bGood; k++ ) if( m.Prio[m.M[k]] < m.Prio[m.M[k - 1]] ) bGood = false; }
					if( bGood ) foreach( Mat m in Ms ) if( Lk.Off( m.Vol, m.Of, null ) > OffOf[m.Vol] ) bGood = false;
				}
				if( bGood ) { if( bSay ) Console.WriteLine( "      by the keys: {0} triangles laid, try {1}", N, nTry ); return true; }
				foreach( var kv in Keep ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in KeepM ) { q.m.M = q.M; q.m.Forced = q.Forced; q.m.BackForced = q.BackForced; q.m.End = q.End; q.m.Hot = q.Hot; q.m.Prio = q.Prio; Lk.Put( q.m ); }
			}
			if( bSay ) Console.WriteLine( "      by the keys: {0} of {1} triangles laid at most; {2} whole orders, {3} with every list right", nDeep, N, nLaid, nRight ); return false;
		}
		static void _KeyKinds( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, int nTries, string sWorld, bool bSay ) {
			var V = x.W.Volumes.Where( v => v.Key != 0 ).ToList(); if( V.Count == 0 ) return; long nTop = V.Max( v => (long)v.Key ); var Far = V.ToDictionary( v => v.ID, v => nTop - (long)v.Key ); long nMax = Far.Values.Max(); var Tch = new Touch( x.W, x.M.Read( x.M.Find( sWorld + ".wld" ) ) );
			var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var Corner = new Dictionary<int, float[]>(); int nL = 0; foreach( string l in File.ReadLines( sFile ) ) Corner[nL++] = l.Split( '\t' )[0].Split( ' ' ).Select( s => float.Parse( s, System.Globalization.CultureInfo.InvariantCulture ) ).ToArray();
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			var Kong = KindOrder.KongOrder( x.F ); var After = new Dictionary<string, HashSet<string>>(); var MatOf = new Dictionary<string, ApeMaterial>(); Func<string, bool> Tr = k => KindOrder.IsTranslucent( MatOf[k] );
			foreach( ApeSegment sg in x.F.Segments ) { if( sg.Name == "kinds" ) continue; var L = Kong[sg]; for( int i = 0; i < L.Count; i++ ) { string k = KindOrder.FullKey( L[i] ); MatOf[k] = L[i]; HashSet<string> h; if( !After.TryGetValue( k, out h ) ) After[k] = h = new HashSet<string>(); if( ((L[i].Flags | L[i].Commands.Flags) & 1u) == 0 ) for( int j = 0; j < i; j++ ) if( ((L[j].Flags | L[j].Commands.Flags) & 1u) == 0 ) h.Add( KindOrder.FullKey( L[j] ) ); } }
			// (a kind that nothing left stands after; the first whose triangles go so)
			var Left = MatOf.Keys.ToList(); long p0 = 0; int nDone = 0;
			while( p0 <= nMax ) {
				bool bGot = false;
				foreach( string k in Left.Where( k => !Left.Any( q => q != k && (After[q].Contains( k ) || (Tr( q ) && !Tr( k ))) ) ).ToList() ) {
					var Ms = All.Where( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) == k ).ToList(); if( Ms.Count == 0 ) continue;
					if( bSay ) Console.WriteLine( "    keys: {0} flags {1:x}, {2} before the end", MatOf[k].Layers[0].Texnames[0], MatOf[k].Flags | MatOf[k].Commands.Flags, p0 );
					if( !_Schedule( x, Ms, Ls, Lk, Par, Cu, Far, Tch, p0, OffOf, Corner, nTries, sWorld, bSay ) ) continue;
					var Seen = new HashSet<long>(); foreach( Mat m in Ms ) for( int i = 0; i < m.Tris; i++ ) { int p; Seen.Add( Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i ); }
					p0 += Seen.Count; Left.Remove( k ); bGot = true; nDone++; break;
				}
				if( !bGot ) break;
			}
			Console.WriteLine( "{0}: the last triangles by the volumes' keys: {1} of {2} laid, {3} kinds", sWorld, Math.Min( p0, nMax + 1 ), nMax + 1, nDone );
		}

