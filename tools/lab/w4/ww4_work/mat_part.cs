		// One material of a volume: its lists' orders merged into one (see above).  Run again from the page it began with when a list or a wish changes...
		class Mat {
			public World x; public int Vol, Seg, Mtl, First, Tris; public bool Two, Say; public List<LJ> Mine; public Dictionary<int, RChart> Of; public Page Begin, End; public Tally Y;
			public List<int> M; public int Forced, BackForced;
			public List<Tuple<int, int>> Wish = new List<Tuple<int, int>>();		// (first before second: the edges' links ask for it)
			List<List<int>> Chains = new List<List<int>>();
			RChart _Chart( int n, bool b ) { RChart c; return Of.TryGetValue( First + n + (b ? Tris : 0), out c ) ? c : null; }
			void _Make() {
				Chains.Clear(); var In = new HashSet<int>();
				foreach( LJ a in Mine ) for( int nPass = 0; nPass < (Two ? 2 : 1); nPass++ ) {
					var Ch = a.K.Select( k => a.T[k] - First - nPass * Tris ).Where( n => n >= 0 && n < Tris ).ToList();
					if( Ch.Count > 0 ) { Chains.Add( Ch ); if( nPass == 0 ) foreach( int n in Ch ) In.Add( n ); }
				}
				var Rest = Enumerable.Range( 0, Tris ).Where( n => !In.Contains( n ) ).ToList();
				if( Rest.Count > 0 ) Chains.Add( Rest );
			}
			// (false: the wishes contradict the lists)
			public bool Run() {
				_Make();
				var Before = new List<Tuple<int, int>>();		// (first before second, asked for by the backs)
				int nBest = int.MaxValue; List<int> MBest = null; Page PgBest = null; int nBestF = 0, nBestB = 0; bool bWish = true;
				for( int nRound = 0; nRound < 400; nRound++ ) {
					Page Now = Begin.Copy(); var Mt = new List<int>(); int nForced = 0, nBackForced = 0; bool bAgain = false;
					int[] anAt = new int[Chains.Count]; bool[] abIn = new bool[Tris];
					var InN = new int[Tris]; foreach( var Ch in Chains ) foreach( int n in Ch ) InN[n]++;
					var Need = new Dictionary<int, List<int>>(); foreach( var b in Before.Concat( Wish ) ) { List<int> l; if( !Need.TryGetValue( b.Item2, out l ) ) Need[b.Item2] = l = new List<int>(); l.Add( b.Item1 ); }
					while( Mt.Count < Tris && !bAgain ) {
						// (the triangles next in every list that has them)
						var Heads = new Dictionary<int, int>();
						for( int c = 0; c < Chains.Count; c++ ) { while( anAt[c] < Chains[c].Count && abIn[Chains[c][anAt[c]]] ) anAt[c]++; if( anAt[c] < Chains[c].Count ) { int h; Heads.TryGetValue( Chains[c][anAt[c]], out h ); Heads[Chains[c][anAt[c]]] = h + 1; } }
						List<int> nd;
						var Free = Heads.Where( h => h.Value == InN[h.Key] && (!Need.TryGetValue( h.Key, out nd ) || nd.All( b => abIn[b] )) ).Select( h => h.Key ).OrderBy( n => n ).ToList();
						if( Free.Count == 0 ) {
							if( Before.Count > 0 ) { Before.Clear(); nRound = Math.Max( nRound, 398 ); bAgain = true; break; }
							bWish = false;
							Free = Heads.Keys.OrderBy( n => n ).Take( 1 ).ToList();		// (lists that contradict each other)
						}
						int nPick = -1;
						foreach( int n in Free ) { RChart c = _Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } }
						if( nPick < 0 ) foreach( int n in Free ) if( Now.Fits( _Chart( n, false ) ) ) { nPick = n; Now.Lay( _Chart( n, false ) ); break; }
						if( nPick < 0 ) {
							// (none begins a chart that fits: which would, of this material's)
							var Fit = Enumerable.Range( 0, Tris ).Where( n => !abIn[n] ).GroupBy( n => _Chart( n, false ) ).Where( g => g.Key != null && !Now.Begun.Contains( g.Key ) && Now.Fits( g.Key ) ).ToList();
							if( !Two && _MoveUp( Fit, Now, abIn ) ) { Y.Moved++; _Make(); InN = new int[Tris]; foreach( var Ch in Chains ) foreach( int n in Ch ) InN[n]++; anAt = new int[Chains.Count]; continue; }
							// (left: the chart laid as retail has it, its triangle out of place)
							nForced++;
							if( Say ) Console.WriteLine( "    {0}.{1} {2}: triangle {3} of {4}: next {5} begin charts that do not fit; {6}", Vol, Mtl, x.F.Segments[Seg].Materials[Mtl].Layers[0].Texnames[0], Mt.Count, Tris, string.Join( ",", Free ), Fit.Count == 0 ? "none of this material's does" : "wanted " + string.Join( " or ", Fit.Take( 4 ).Select( g => string.Join( ",", g.Take( 4 ) ) ) ) );
							if( Fit.Count > 0 ) Now.Lay( Fit[0].Key ); else { nPick = Free[0]; Now.Lay( _Chart( nPick, false ) ); }
							if( nPick < 0 ) continue;
						}
						abIn[nPick] = true; Mt.Add( nPick );
					}
					if( bAgain ) continue;
					if( Two ) {
						for( int k = 0; k < Tris; k++ ) {
							RChart c = _Chart( Mt[k], true ); if( c == null || Now.Begun.Contains( c ) ) continue;
							if( Now.Fits( c ) ) { Now.Lay( c ); continue; }
							var Fit = Mt.Skip( k + 1 ).GroupBy( n => _Chart( n, true ) ).Where( g => g.Key != null && !Now.Begun.Contains( g.Key ) && Now.Fits( g.Key ) ).ToList();
							nBackForced++;
							if( nBackForced == 1 && nForced == 0 && nRound < 397 ) foreach( var g in Fit ) foreach( int n in g ) {
								var b = Tuple.Create( n, Mt[k] );
								if( bAgain || Before.Contains( b ) || Before.Contains( Tuple.Create( Mt[k], n ) ) || Chains.Any( Ch => { int p = Ch.IndexOf( Mt[k] ), q = Ch.IndexOf( n ); return p >= 0 && q > p; } ) ) continue;
								Before.Add( b ); bAgain = true;
							}
							if( Fit.Count > 0 ) { Now.Lay( Fit[0].Key ); k--; } else Now.Lay( c );
						}
					}
					if( nForced + nBackForced < nBest ) { nBest = nForced + nBackForced; MBest = Mt; PgBest = Now; nBestF = nForced; nBestB = nBackForced; }
					if( nBest == 0 || !bAgain ) break;
				}
				M = MBest; End = PgBest; Forced = nBestF; BackForced = nBestB;
				return bWish && M != null;
			}
			bool _MoveUp( List<IGrouping<RChart, int>> Fit, Page Now, bool[] abIn ) {
				foreach( var g in Fit ) foreach( int n in g ) foreach( LJ a in Mine ) {
					var Idx = a.K.Select( k => a.T[k] - First ).ToList(); int p = Idx.IndexOf( n ), q = 0; if( p < 0 ) continue;
					while( q < p && !(Idx[q] >= 0 && Idx[q] < Tris && !abIn[Idx[q]]) ) q++;
					if( q >= p ) continue;
					// (up to the list's next place; or what begins charts that do not fit, behind it)
					var Up = Enumerable.Range( 0, a.K.Count ).ToList(); Up.RemoveAt( p ); Up.Insert( q, p );
					for( int r = 0; r < 3; r++ ) if( _Try( a, Up, q, r ) ) return true;
					var Bad = new List<int>(); var Ok = new List<int>();
					for( int z = q; z < p; z++ ) { RChart c = _Chart( Idx[z], false ); if( c != null && !Now.Begun.Contains( c ) && c != g.Key ) Bad.Add( z ); else Ok.Add( z ); }
					if( _Try( a, Enumerable.Range( 0, q ).Concat( Ok ).Concat( new[] { p } ).Concat( Bad ).Concat( Enumerable.Range( p + 1, a.K.Count - p - 1 ) ).ToList() ) ) return true;
				}
				return false;
			}
			// (written into the source: the triangles in the merged order, a stripped list's from the corners its order has)
			public void Write() {
				ApeSegment sg = x.F.Segments[Seg]; ApeMaterial m = sg.Materials[Mtl];
				uint[] Was = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray(); int[] anTurn = new int[Tris];
				if( !Two ) foreach( LJ a in Mine ) for( int p = 0; p < a.K.Count; p++ ) { int n = a.T[a.K[p]] - First; if( n >= 0 && n < Tris ) anTurn[n] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[p]], a.P[p][0] ) ); }
				for( int k = 0; k < Tris; k++ ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)m.FirstIndex + k * 3 + c] = Was[M[k] * 3 + (anTurn[M[k]] + c) % 3];
			}
		}

		// The edge links for any order of the world's triangles (LightPack.Neighbours), from the pairs that share an edge found once...
		class Links {
			World x; public int[][] To; int[][] Ei, Ej;		// (each triangle's sharers either way; its own edge and theirs, as the scan from it names them)
			int[] Pos, Order, Found; int[][] E;
			public Links( World w ) {
				x = w; var T = x.T; int n = T.Count; const double EPS = 0.01;
				Func<float, long> Cell = v => (long)Math.Floor( v / EPS );
				var Grid = new Dictionary<Tuple<long, long, long>, List<int>>();
				for( int i = 0; i < n; i++ ) for( int c = 0; c < 3; c++ ) { var k = Tuple.Create( Cell( T[i].P[3 * c] ), Cell( T[i].P[3 * c + 1] ), Cell( T[i].P[3 * c + 2] ) ); List<int> L; if( !Grid.TryGetValue( k, out L ) ) Grid[k] = L = new List<int>(); if( L.Count == 0 || L[L.Count - 1] != i ) L.Add( i ); }
				float[] Cen = new float[n * 3], Rad = new float[n];
				for( int i = 0; i < n; i++ ) {
					float[] o = new float[3];
					for( int k = 0; k < 3; k++ ) {
						float lo = Math.Min( T[i].P[k], Math.Min( T[i].P[3 + k], T[i].P[6 + k] ) ), hi = Math.Max( T[i].P[k], Math.Max( T[i].P[3 + k], T[i].P[6 + k] ) );
						Cen[3 * i + k] = (float)(((double)lo + hi) * 0.5); o[k] = hi - Cen[3 * i + k];
					}
					Rad[i] = IntelSse.Rcp( IntelSse.Rsqrt( (float)((double)o[0] * o[0] + (double)o[1] * o[1] + (double)o[2] * o[2]) ) );
				}
				To = new int[n][]; Ei = new int[n][]; Ej = new int[n][];
				Func<int, int, int> EdgeOf = ( a, b ) => a + b == 1 ? 0 : a + b == 3 ? 1 : 2;
				for( int i = 0; i < n; i++ ) {
					var Near = new SortedSet<int>(); var t = new List<int>(); var ei = new List<int>(); var ej = new List<int>();
					for( int c = 0; c < 3; c++ ) {
						long gx = Cell( T[i].P[3 * c] ), gy = Cell( T[i].P[3 * c + 1] ), gz = Cell( T[i].P[3 * c + 2] );
						for( long dx = -1; dx <= 1; dx++ ) for( long dy = -1; dy <= 1; dy++ ) for( long dz = -1; dz <= 1; dz++ ) { List<int> L; if( Grid.TryGetValue( Tuple.Create( gx + dx, gy + dy, gz + dz ), out L ) ) foreach( int j in L ) if( j != i ) Near.Add( j ); }
					}
					foreach( int j in Near ) {
						float fD = Rad[i] + Rad[j]; bool bApart = false;
						for( int k = 0; k < 3; k++ ) if( Math.Abs( Cen[3 * i + k] - Cen[3 * j + k] ) > fD ) bApart = true;
						if( bApart ) continue;
						int[] ci = new int[2], cj = new int[2]; int m = 0;
						for( int a = 0; a < 3 && m < 2; a++ ) for( int b = 0; b < 3; b++ ) if( Math.Abs( (double)T[i].P[3 * a] - T[j].P[3 * b] ) < EPS && Math.Abs( (double)T[i].P[3 * a + 1] - T[j].P[3 * b + 1] ) < EPS && Math.Abs( (double)T[i].P[3 * a + 2] - T[j].P[3 * b + 2] ) < EPS ) { ci[m] = a; cj[m] = b; m++; break; }
						if( m != 2 ) continue;
						t.Add( j ); ei.Add( EdgeOf( ci[0], ci[1] ) ); ej.Add( EdgeOf( cj[0], cj[1] ) );
					}
					To[i] = t.ToArray(); Ei[i] = ei.ToArray(); Ej[i] = ej.ToArray();
				}
				Pos = Enumerable.Range( 0, n ).ToArray(); Order = Enumerable.Range( 0, n ).ToArray(); Found = new int[n]; E = Enumerable.Range( 0, n ).Select( i => new int[3] ).ToArray();
			}
			public void Put( Mat m ) {
				for( int k = 0; k < m.Tris; k++ ) for( int b = 0; b < (m.Two ? 2 : 1); b++ ) { int i = m.First + m.M[k] + b * m.Tris, p = m.First + k + b * m.Tris; Pos[i] = p; Order[p] = i; }
			}
			public int At( int i ) { return Pos[i]; }
			// The volume's triangles in charts that are not retail's; Bad gets them...
			public int Off( int nVol, Dictionary<int, RChart> Of, List<int> Bad ) {
				var T = x.T; int n = T.Count;
				for( int i = 0; i < n; i++ ) { Found[i] = 0; E[i][0] = E[i][1] = E[i][2] = -1; }
				var L = new List<int>();
				for( int p = 0; p < n; p++ ) {
					int i = Order[p]; if( Found[i] >= 3 ) continue;
					int[] to = To[i]; L.Clear();
					for( int q = 0; q < to.Length; q++ ) if( Pos[to[q]] > p ) { int z = L.Count; L.Add( q ); while( z > 0 && Pos[to[L[z - 1]]] > Pos[to[q]] ) { L[z] = L[z - 1]; z--; } L[z] = q; }
					foreach( int q in L ) { if( Found[i] >= 3 ) break; E[i][Ei[i][q]] = to[q]; Found[i]++; E[to[q]][Ej[i][q]] = i; Found[to[q]]++; }
				}
				int nOff = 0; var Taken = new HashSet<int>(); var Todo = new Stack<int>(); var Set = new List<int>();
				for( int p = 0; p < n; p++ ) {
					int i = Order[p]; if( T[i].Vol != nVol || T[i].Unlit || !Taken.Add( i ) ) continue;
					float[] n0 = T[i].N; int nAxis = LightPack._Axis( n0 ); Set.Clear(); Set.Add( i ); Todo.Push( i );
					while( Todo.Count > 0 ) {
						int k = Todo.Pop();
						for( int e = 0; e < 3; e++ ) {
							int j = E[k][e]; if( j < 0 || T[j].Unlit || T[j].Vol != nVol || Taken.Contains( j ) ) continue;
							float[] m = T[j].N; if( !(n0[0] * m[0] + n0[1] * m[1] + n0[2] * m[2] > 0.9f) || LightPack._Axis( m ) != nAxis ) continue;
							Taken.Add( j ); Set.Add( j ); Todo.Push( j );
						}
					}
					RChart c; Of.TryGetValue( i, out c );
					if( c != null && c.Tris.Count == Set.Count && Set.All( j => { RChart d; return Of.TryGetValue( j, out d ) && d == c; } ) ) continue;
					nOff += Set.Count; if( Bad != null ) { Bad.AddRange( Set ); if( c != null ) Bad.AddRange( c.Tris ); }
				}
				return nOff;
			}
		}

		// Where a chart is not retail's, triangles about its edges change places, in a list as far as it stays retail's, between lists by a wish...
		static int _Link( World x, int nVol, List<Mat> Ms, Links Lk, Dictionary<int, RChart> Of, bool bSay, ref int nSteps ) {
			foreach( Mat m in Ms ) Lk.Put( m );
			Func<int, Mat> MatOf = i => Ms.FirstOrDefault( m => i >= m.First && i < m.First + m.Tris * (m.Two ? 2 : 1) );
			var Bad = new List<int>(); int nOff = Lk.Off( nVol, Of, Bad );
			for( bool bAny = true; bAny && nOff > 0; ) {
				bAny = false;
				var Pairs = new List<Tuple<int, int>>(); var Seen = new HashSet<Tuple<int, int>>();
				foreach( int i in Bad.Distinct() ) {
					var Round = Lk.To[i].Concat( new[] { i } ).ToList();
					foreach( int a in Round ) foreach( int b in Lk.To[a] ) { var p = Lk.At( a ) < Lk.At( b ) ? Tuple.Create( a, b ) : Tuple.Create( b, a ); if( Seen.Add( p ) ) Pairs.Add( p ); }
				}
				foreach( var pr in Pairs ) {
					// (a comes before b now: b before a)
					int a = pr.Item1, b = pr.Item2; Mat m = MatOf( a ); if( m == null || m != MatOf( b ) || Lk.At( a ) > Lk.At( b ) ) continue;
					int na = (a - m.First) % m.Tris, nb = (b - m.First) % m.Tris; if( na == nb ) continue;
					var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepW = m.Wish.ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End;
					for( int nWay = 0; nWay < 8; nWay++ ) {
						LJ L = m.Two ? null : m.Mine.FirstOrDefault( l => l.T.Contains( a ) && l.T.Contains( b ) ); bool bDone;
						if( L == null ) { if( nWay > 0 ) break; m.Wish.Add( Tuple.Create( nb, na ) ); bDone = true; }
						else {
							int p = L.K.FindIndex( k => L.T[k] == a ), q = L.K.FindIndex( k => L.T[k] == b ); if( p < 0 || q < 0 || p > q ) break;
							var New = Enumerable.Range( 0, L.K.Count ).ToList(); int nAt;
							if( nWay < 3 ) { New.RemoveAt( q ); New.Insert( p, q ); nAt = p; } else if( nWay < 6 ) { New.RemoveAt( p ); New.Insert( q, p ); nAt = q; } else if( nWay == 6 ) { New[p] = q; New[q] = p; nAt = -1; } else break;
							bDone = _Try( L, New, nAt, nWay % 3 );
						}
						if( !bDone ) continue;
						nSteps++;
						if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
							Lk.Put( m ); int nNow = Lk.Off( nVol, Of, null );
							if( nNow < nOff ) { nOff = nNow; bAny = true; break; }
						}
						for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; }
						m.Wish = KeepW.ToList(); m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; Lk.Put( m );
					}
					if( nOff == 0 ) break;
				}
				Bad.Clear(); Lk.Off( nVol, Of, Bad );
			}
			if( bSay && nOff > 0 ) foreach( var g in Bad.Distinct().GroupBy( i => { RChart c; return Of.TryGetValue( i, out c ) ? c : null; } ).Take( 12 ) ) Console.WriteLine( "    chart off: {0}", string.Join( " ", g.Take( 30 ).Select( i => x.T[i].Mtl + ":" + x.T[i].Index + (x.T[i].Back ? "b" : "") ) ) );
			return nOff;
		}

