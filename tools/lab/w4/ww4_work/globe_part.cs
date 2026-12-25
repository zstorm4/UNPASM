		// One order of the world's triangles a kind, made from the lists' (or the volumes') own; a list that goes against it is made anew by it, its units
		// taken in that order wherever the list lets them; until none does...
		static Dictionary<long, int> _Rank( World x, IEnumerable<List<int>> Chains, Dictionary<int, int> Par, Dictionary<long, int> Was, Random Rng, out int nCircles ) {
			var To = new Dictionary<long, HashSet<long>>(); var In = new Dictionary<long, int>(); var Fst = new Dictionary<long, int>(); nCircles = 0;
			foreach( List<int> Seq in Chains ) { long nLast = 0; bool b0 = true; foreach( int i in Seq ) { int p; long nd = Par.TryGetValue( i, out p ) ? -1L - p : i; if( !In.ContainsKey( nd ) ) { In[nd] = 0; To[nd] = new HashSet<long>(); int f; Fst[nd] = Was != null && Was.TryGetValue( nd, out f ) ? f : 1000000 + Fst.Count; } if( !b0 && nd != nLast && To[nLast].Add( nd ) ) In[nd]++; nLast = nd; b0 = false; } }
			var Free = new SortedSet<Tuple<int, long>>(); foreach( var kv in In ) if( kv.Value == 0 ) Free.Add( Tuple.Create( Fst[kv.Key], kv.Key ) ); var Rank = new Dictionary<long, int>();
			while( Rank.Count < In.Count ) {
				long nd; if( Free.Count > 0 ) { var f = Free.Min; Free.Remove( f ); nd = f.Item2; }
				else {
					// (a circle: the one that fewest hold back; of several one drawn)
					nCircles++; int nMin = int.MaxValue; var W = new List<long>(); foreach( var kv in In ) if( !Rank.ContainsKey( kv.Key ) ) { if( kv.Value < nMin ) { nMin = kv.Value; W.Clear(); } if( kv.Value == nMin ) W.Add( kv.Key ); } nd = W[Rng.Next( W.Count )];
				}
				if( Rank.ContainsKey( nd ) ) continue; Rank[nd] = Rank.Count; foreach( long t in To[nd] ) if( --In[t] == 0 && !Rank.ContainsKey( t ) ) Free.Add( Tuple.Create( Fst[t], t ) );
			}
			return Rank;
		}
		static void _Globe( World x, List<Mat> All, List<LJ> Ls, Links Lk, string sFile, int nRounds, string sWorld, bool bSay ) {
			var Par = _ParentOf( sFile, Ls ); var Cu = _Cuts( x, Ls, sFile, Par, sWorld, false ); var Rng = new Random( 5 );
			var OffOf = new Dictionary<int, int>(); foreach( int v in All.Select( m => m.Vol ).Distinct() ) OffOf[v] = Lk.Off( v, All.First( m => m.Vol == v ).Of, null );
			foreach( var g in All.GroupBy( m => KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ) ) ) {
				var Ms = g.ToList(); if( Ms.Count < 2 ) continue; string sTex = x.F.Segments[Ms[0].Seg].Materials[Ms[0].Mtl].Layers[0].Texnames[0];
				Func<IEnumerable<List<int>>> ByLists = () => Ms.SelectMany( m => m.Fronts().Select( L => L.Select( n => m.First + n ).ToList() ) ), ByVols = () => Ms.Select( m => m.M.Select( n => m.First + n ).ToList() );
				Dictionary<long, int> Rank = null; int nC = 0, nC0 = -1, nBest = int.MaxValue, nRemade = 0; var Lists = Ms.SelectMany( m => m.Mine ).Where( a => a.Strip && a.Right ).Distinct().ToList(); var BestP = new Dictionary<LJ, Tuple<List<int[]>, List<int>>>();
				for( int nRound = 0; nRound < nRounds; nRound++ ) {
					Rank = _Rank( x, ByLists(), Par, nRound % 5 == 4 ? null : Rank, Rng, out nC ); if( nC0 < 0 ) nC0 = nC;
					if( nC < nBest ) { nBest = nC; foreach( LJ a in Lists ) BestP[a] = Tuple.Create( a.P, a.K ); }
					if( nC == 0 ) break;
					Func<int, int> RankOf = i => { int p; return Rank[Par.TryGetValue( i, out p ) ? -1L - p : i]; };
					foreach( LJ a in Lists.OrderBy( q => Rng.Next() ) ) {
						bool bGoes = false; int nLast = -1; foreach( int k in a.K ) { int r = RankOf( a.T[k] ); if( r < nLast ) { bGoes = true; break; } nLast = r; } if( !bGoes ) continue;
						string sSay; List<int[]> P = _SolveUnits( a, Par, Cu, 400, Rng.Next( 100000 ), out sSay, k => RankOf( a.T[k] ) ); if( P == null ) continue;
						nRemade++; _Take( a, P );
					}
				}
				foreach( LJ a in Lists ) { a.P = BestP[a].Item1; a.K = BestP[a].Item2; }
				// (the lists of a material laid together by the order, as far as the charts let them)
				int nV0 = -1, nV = 0, nVBest = int.MaxValue; var BestM = new Dictionary<Mat, int[]>(); int nLeft = 0; Rank = _Rank( x, ByLists(), Par, null, Rng, out nC );
				for( int nRound = 0; nRound < nRounds; nRound++ ) {
					nLeft = 0;
					foreach( Mat m in Ms ) {
						var KeepM = m.M; int nF = m.Forced, nB = m.BackForced; Page KeepE = m.End; var KeepH = m.Hot; int[] KeepP = m.Prio; var KeepW = m.Wish.ToList(); var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList();
						m.Prio = Enumerable.Range( 0, m.Tris ).Select( i => { int p, r; return Rank.TryGetValue( Par.TryGetValue( m.First + i, out p ) ? -1L - p : m.First + i, out r ) ? r : i; } ).ToArray(); m.Wish.Clear();
						bool b = m.Run() && m.Forced + m.BackForced <= nF + nB; if( b ) { Lk.Put( m ); b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
						if( !b ) { nLeft++; m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.End = KeepE; m.Hot = KeepH; m.Prio = KeepP; m.Wish = KeepW; for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; } Lk.Put( m ); } else OffOf[m.Vol] = Lk.Off( m.Vol, m.Of, null );
					}
					Rank = _Rank( x, ByVols(), Par, Rank, Rng, out nV ); if( nV0 < 0 ) nV0 = nV; if( nV == 0 ) break;
				}
				if( bSay || nC > 0 || nV > 0 ) Console.WriteLine( "    {0}: {1} volumes; circles by the lists {2} -> {3} ({4} lists made anew), by the volumes {5} -> {6} ({7} materials not laid by it)", sTex, Ms.Count, nC0, nC, nRemade, nV0, nV, nLeft );
				m_nCirc[0] += nC; m_nCirc[1] += nV;
			}
			Console.WriteLine( "{0}: one order of the world's triangles: {1} circles by the lists, {2} by the volumes", sWorld, m_nCirc[0], m_nCirc[1] ); m_nCirc = new int[2];
		}
		static int[] m_nCirc = new int[2];

