		// Triangles at one offset that hang together by no edge are charts of their own that landed alike...
		static List<RChart> _Parted( World x, List<RChart> C, double fLumel, int W, int H, Dictionary<RChart, double[]> Off ) {
			var Out = new List<RChart>();
			foreach( RChart c in C ) {
				int n = c.Tris.Count; int[] anUp = Enumerable.Range( 0, n ).ToArray();
				Func<int, int> Root = null; Root = i => anUp[i] == i ? i : (anUp[i] = Root( anUp[i] ));
				for( int i = 0; i < n; i++ ) for( int j = 0; j < i; j++ ) {
					if( Root( i ) == Root( j ) ) continue;
					float[] p = x.T[c.Tris[i]].P, q = x.T[c.Tris[j]].P; int nSame = 0;
					for( int a = 0; a < 3; a++ ) for( int b = 0; b < 3; b++ ) if( Math.Abs( p[3 * a] - q[3 * b] ) < 0.01 && Math.Abs( p[3 * a + 1] - q[3 * b + 1] ) < 0.01 && Math.Abs( p[3 * a + 2] - q[3 * b + 2] ) < 0.01 ) { nSame++; break; }
					if( nSame >= 2 ) anUp[Root( i )] = Root( j );
				}
				var Gs = Enumerable.Range( 0, n ).GroupBy( i => Root( i ) ).ToList();
				if( Gs.Count == 1 ) { Out.Add( c ); continue; }
				double[] o = Off[c];
				foreach( var g in Gs ) { RChart d = new RChart { Tris = g.Select( i => c.Tris[i] ).ToList() }; _Box( x, d, o[0], o[1], fLumel, W, H ); Off[d] = o; Out.Add( d ); }
			}
			return Out;
		}
		static void _Box( World x, RChart c, double u, double v, double fLumel, int W, int H ) {
			var b = new LightPack.Chart(); b.Tris = c.Tris;
			LightPack._Boxes( x.T, new List<LightPack.Chart> { b }, (float)fLumel );
			double fU = u + b.Min[b.AxU] / fLumel - 0.5, fV = v + b.Min[b.AxV] / fLumel - 0.5;
			c.U = (int)Math.Round( fU ); c.V = (int)Math.Round( fV ); c.W = Math.Min( W, Math.Max( 6, b.W ) ); c.H = Math.Min( H, Math.Max( 6, b.H ) );
			c.Whole = Math.Abs( fU - c.U ) <= 0.3 && Math.Abs( fV - c.V ) <= 0.3;
		}

		// One volume's materials gone through in pasm's order, each one's triangles merged from its lists so that every chart begins where
		// the packing gives it retail's place; where no list's next triangle does, one that would is moved up in its list as far as the list
		// stays retail's...
		class Page {
			public int[] Top; public int W, H; public HashSet<RChart> Begun = new HashSet<RChart>();
			public Page Copy() { return new Page { Top = (int[])Top.Clone(), W = W, H = H, Begun = new HashSet<RChart>( Begun ) }; }
			public bool Fits( RChart c ) { int u, v; return _Place( Top, W, H, c.W, c.H, out u, out v ) && u == c.U && v == c.V; }
			public void Lay( RChart c ) { for( int k = 0; k < c.W; k++ ) Top[c.U + k] = Math.Max( Top[c.U + k], c.V + c.H ); Begun.Add( c ); }
		}
		class Tally { public int Forced, Moved, Mats, BackForced, Mixed; }

		static int _Place1( LJ a, World x, int nSeg, int nMtl, int nIndex, bool bBack ) {
			for( int p = 0; p < a.K.Count; p++ ) { int i = a.T[a.K[p]]; if( i >= 0 && x.T[i].Seg == nSeg && x.T[i].Mtl == nMtl && x.T[i].Index == nIndex && x.T[i].Back == bBack ) return p; }
			return -1;
		}
		static bool _Try( LJ a, List<int> PNew, int nTurnAt = -1, int nTurn = 0 ) {
			var P = PNew.Select( p => (int[])a.P[p].Clone() ).ToList(); var K = PNew.Select( p => a.K[p] ).ToList();
			if( nTurnAt >= 0 && nTurn > 0 ) { int[] t = P[nTurnAt]; P[nTurnAt] = new[] { t[nTurn], t[(nTurn + 1) % 3], t[(nTurn + 2) % 3] }; }
			if( !a.Strip && a.Right ) return false;
			if( a.Right && _Wrong( a, P, true ) != 0 ) return false;
			a.P = P; a.K = K; return true;
		}

		static void _Material( World x, int nVol, int nSeg, int nMtl, int nFirstT, List<LJ> Lists, Dictionary<int, RChart> Of, Page Pg, Tally Y, bool bSay ) {
			ApeSegment sg = x.F.Segments[nSeg]; ApeMaterial m = sg.Materials[nMtl]; int nTris = (int)m.NumIndices / 3; bool bTwo = m.Layers[0].TwoSided != 0;
			Func<int, bool, RChart> Chart = ( n, b ) => { RChart c; return Of.TryGetValue( nFirstT + n + (b ? nTris : 0), out c ) ? c : null; };
			var Mine = Lists.Where( a => a.T.Any( i => i >= nFirstT && i < nFirstT + nTris * (bTwo ? 2 : 1) ) ).ToList();
			var Chains = new List<List<int>>(); var Whose = new List<LJ>();
			Action Make = () => {
				Chains.Clear(); Whose.Clear(); var In = new HashSet<int>();
				foreach( LJ a in Mine ) for( int nPass = 0; nPass < (bTwo ? 2 : 1); nPass++ ) {
					var Ch = a.K.Select( k => a.T[k] - nFirstT - nPass * nTris ).Where( n => n >= 0 && n < nTris ).ToList();
					if( Ch.Count > 0 ) { Chains.Add( Ch ); Whose.Add( nPass == 0 ? a : null ); if( nPass == 0 ) foreach( int n in Ch ) In.Add( n ); }
				}
				var Rest = Enumerable.Range( 0, nTris ).Where( n => !In.Contains( n ) ).ToList();
				if( Rest.Count > 0 ) { Chains.Add( Rest ); Whose.Add( null ); }
			};
			Make(); Y.Mats++;
			var Before = new List<Tuple<int, int>>();		// (first before second, asked for by the backs)
			List<int> M = null; Page Pg0 = Pg; int nForced = 0, nBackForced = 0, nBest = int.MaxValue; List<int> MBest = null; Page PgBest = null; int nBestF = 0, nBestB = 0;
			for( int nRound = 0; nRound < 400; nRound++ ) {
				Page Now = Pg0.Copy(); M = new List<int>(); nForced = nBackForced = 0; bool bAgain = false;
				int[] anAt = new int[Chains.Count]; bool[] abIn = new bool[nTris];
				var InN = new int[nTris]; foreach( var Ch in Chains ) foreach( int n in Ch ) InN[n]++;
				while( M.Count < nTris && !bAgain ) {
					// (the triangles next in every list that has them)
					var Heads = new Dictionary<int, int>();
					for( int c = 0; c < Chains.Count; c++ ) { while( anAt[c] < Chains[c].Count && abIn[Chains[c][anAt[c]]] ) anAt[c]++; if( anAt[c] < Chains[c].Count ) { int h; Heads.TryGetValue( Chains[c][anAt[c]], out h ); Heads[Chains[c][anAt[c]]] = h + 1; } }
					var Free = Heads.Where( h => h.Value == InN[h.Key] && !Before.Any( b => b.Item2 == h.Key && !abIn[b.Item1] ) ).Select( h => h.Key ).OrderBy( n => n ).ToList();
					if( Free.Count == 0 ) {
						if( Before.Count > 0 ) { Before.Clear(); nRound = Math.Max( nRound, 398 ); bAgain = true; break; }
						Free = Heads.Keys.OrderBy( n => n ).Take( 1 ).ToList();		// (lists that contradict each other)
					}
					int nPick = -1;
					foreach( int n in Free ) { RChart c = Chart( n, false ); if( c == null || Now.Begun.Contains( c ) ) { nPick = n; break; } }
					if( nPick < 0 ) foreach( int n in Free ) if( Now.Fits( Chart( n, false ) ) ) { nPick = n; Now.Lay( Chart( n, false ) ); break; }
					if( nPick < 0 ) {
						// (none begins a chart that fits: which would, of this material's)
						var Fit = Enumerable.Range( 0, nTris ).Where( n => !abIn[n] ).GroupBy( n => Chart( n, false ) ).Where( g => g.Key != null && !Now.Begun.Contains( g.Key ) && Now.Fits( g.Key ) ).ToList();
						bool bMoved = false;
						if( !bTwo ) foreach( var g in Fit ) {
							foreach( int n in g ) {
								foreach( LJ a in Mine ) {
									int p = _Place1( a, x, nSeg, nMtl, n, false ); if( p < 0 ) continue;
									var Idx = a.K.Select( k => a.T[k] - nFirstT ).ToList();
									int q = 0; while( q < p && !(Idx[q] >= 0 && Idx[q] < nTris && !abIn[Idx[q]]) ) q++;
									if( q >= p ) continue;
									// (up to the list's next place; or what begins charts that do not fit, behind it)
									var Up = Enumerable.Range( 0, a.K.Count ).ToList(); Up.RemoveAt( p ); Up.Insert( q, p );
									for( int r = 0; r < 3 && !bMoved; r++ ) bMoved = _Try( a, Up, q, r );
									if( !bMoved ) {
										var Bad = new List<int>(); var Ok = new List<int>(); var Seen = new HashSet<RChart>();
										for( int z = q; z < p; z++ ) { RChart c = Chart( Idx[z], false ); if( c != null && !Now.Begun.Contains( c ) && c != g.Key ) Bad.Add( z ); else Ok.Add( z ); }
										bMoved = _Try( a, Enumerable.Range( 0, q ).Concat( Ok ).Concat( new[] { p } ).Concat( Bad ).Concat( Enumerable.Range( p + 1, a.K.Count - p - 1 ) ).ToList() );
									}
									if( bMoved ) break;
								}
								if( bMoved ) break;
							}
							if( bMoved ) break;
						}
						if( bMoved ) { Y.Moved++; Make(); InN = new int[nTris]; foreach( var Ch in Chains ) foreach( int n in Ch ) InN[n]++; anAt = new int[Chains.Count]; continue; }
						// (left: the chart laid as retail has it, its triangle out of place)
						nForced++;
						if( bSay ) Console.WriteLine( "    {0}.{1} {2}: triangle {3} of {4}: next {5} begin charts that do not fit; {6}", nVol, nMtl, m.Layers[0].Texnames[0], M.Count, nTris, string.Join( ",", Free ), Fit.Count == 0 ? "none of this material's does" : "wanted " + string.Join( " or ", Fit.Take( 4 ).Select( g => string.Join( ",", g.Take( 4 ) ) ) ) );
						if( Fit.Count > 0 ) Now.Lay( Fit[0].Key ); else { nPick = Free[0]; Now.Lay( Chart( nPick, false ) ); }
						if( nPick < 0 ) continue;
					}
					abIn[nPick] = true; M.Add( nPick );
				}
				if( bAgain ) continue;
				if( bTwo ) {
					for( int k = 0; k < nTris; k++ ) {
						RChart c = Chart( M[k], true ); if( c == null || Now.Begun.Contains( c ) ) continue;
						if( Now.Fits( c ) ) { Now.Lay( c ); continue; }
						var Fit = M.Skip( k + 1 ).GroupBy( n => Chart( n, true ) ).Where( g => g.Key != null && !Now.Begun.Contains( g.Key ) && Now.Fits( g.Key ) ).ToList();
						nBackForced++;
						if( nBackForced == 1 && nForced == 0 && nRound < 397 ) foreach( var g in Fit ) foreach( int n in g ) {
							var b = Tuple.Create( n, M[k] );
							if( bAgain || Before.Contains( b ) || Before.Contains( Tuple.Create( M[k], n ) ) || Chains.Any( Ch => { int p = Ch.IndexOf( M[k] ), q = Ch.IndexOf( n ); return p >= 0 && q > p; } ) ) continue;
							Before.Add( b ); bAgain = true;
						}
						if( Fit.Count > 0 ) { Now.Lay( Fit[0].Key ); k--; } else Now.Lay( c );
					}
				}
				if( nForced + nBackForced < nBest ) { nBest = nForced + nBackForced; MBest = M; PgBest = Now; nBestF = nForced; nBestB = nBackForced; }
				if( nBest == 0 || !bAgain ) break;
			}
			if( MBest == null ) { Console.WriteLine( "    {0}.{1}: no order", nVol, nMtl ); return; }
			Pg.Top = PgBest.Top; Pg.Begun = PgBest.Begun; Y.Forced += nBestF; Y.BackForced += nBestB;
			// (written into the source: the triangles in the merged order, a stripped list's from the corners its order has)
			uint[] Was = sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ).ToArray(); int[] anTurn = new int[nTris];
			if( !bTwo ) foreach( LJ a in Mine ) for( int p = 0; p < a.K.Count; p++ ) { int n = a.T[a.K[p]] - nFirstT; if( n >= 0 && n < nTris ) anTurn[n] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[p]], a.P[p][0] ) ); }
			for( int k = 0; k < nTris; k++ ) for( int c = 0; c < 3; c++ ) sg.Indices[(int)m.FirstIndex + k * 3 + c] = Was[MBest[k] * 3 + (anTurn[MBest[k]] + c) % 3];
		}

		static void _Merge( World x, string sStore, string sOut, int nOnlyVol, string sWorld, bool bSay ) {
			var Have = _ReadStore( sStore ); int nPut = 0, nBadLine = 0;
			List<LJ> All = _Work( x );
			foreach( LJ a in All ) {
				s_Open = null; string s;
				if( a.Strip && Have.TryGetValue( a.Key, out s ) ) { if( _Take( a, _FromLine( a, s ) ) ) nPut++; else nBadLine++; }
				a.Right = a.Strip ? _Wrong( a, a.P, true ) == 0 : a.P.Zip( a.L.Want, ( p, q ) => p[0] == q[0] && p[1] == q[1] && p[2] == q[2] ).All( b => b );
			}
			s_Open = null;
			Console.WriteLine( "{0}: {1} lists, {2} from the store ({3} do not fit); not right: {4} stripped, {5} others", sWorld, All.Count, nPut, nBadLine, All.Count( a => a.Strip && !a.Right ), All.Count( a => !a.Strip && !a.Right ) );
			int[][] E = LightPack.Neighbours( x.T );
			foreach( int nVol in x.T.Select( t => t.Vol ).Distinct().OrderBy( v => v ).ToList() ) {
				if( nOnlyVol >= 0 && nVol != nOnlyVol ) continue;
				LightPack.Volume Vo = LightPack.Layout( x.T, E, nVol, x.Lumel ); if( Vo.Charts.Count == 0 ) continue;
				var Say = new List<string>(); int W, H; var Off = new Dictionary<RChart, double[]>();
				List<RChart> C = _Charts( x, nVol, Vo.Lumel, out W, out H, Say, Off );
				C = _Parted( x, C, Vo.Lumel, W, H, Off );
				if( C.Any( c => !c.Whole ) || W == 0 ) { Console.WriteLine( "{0} vol {1:00}: retail's charts not read ({2} of {3} off the grid): left", sWorld, nVol, C.Count( c => !c.Whole ), C.Count ); continue; }
				var Of = new Dictionary<int, RChart>(); foreach( RChart c in C ) foreach( int i in c.Tris ) Of[i] = c;
				Page Pg = new Page { Top = new int[W], W = W, H = H }; Tally Y = new Tally(); var Lists = All.Where( a => a.Vol == nVol ).ToList();
				var Firsts = new List<int>(); for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Vol == nVol && x.T[i].Index == 0 && !x.T[i].Back ) Firsts.Add( i );
				foreach( LJ a in Lists ) { int nLast = -1; foreach( int k in a.K ) { int nAt = Firsts.FindLastIndex( q => q <= a.T[k] ); if( nAt < nLast ) { Y.Mixed++; break; } nLast = nAt; } }
				foreach( int i in Firsts ) _Material( x, nVol, x.T[i].Seg, x.T[i].Mtl, i, Lists, Of, Pg, Y, bSay );
				Console.WriteLine( "{0} vol {1:00}: {2} charts, {3} materials: {4} charts out of place ({5} by backs), {6} moves inside lists, {7} lists over two materials out of order", sWorld, nVol, C.Count, Y.Mats, Y.Forced + Y.BackForced, Y.BackForced, Y.Moved, Y.Mixed );
			}
			File.WriteAllBytes( Path.Combine( sOut, sWorld + ".wld" ), x.F.Write() );
		}
