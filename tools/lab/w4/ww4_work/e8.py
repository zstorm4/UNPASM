p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b,n=1):
    global s
    assert s.count(a)>=1,a; s=s.replace(a,b,n)
rep("if( nStart >= 1 && nBestPrefix < 2 ) return null;","if( nBestPrefix < 2 && nRuns > 2000 ) return null;")
rep("					if( nSince > 4000 + 200 * N ) break;","					if( nSince > (nTop < 200000 ? 3000 : 4000 + 200 * N) ) break;")
# region-limited links
rep("			// The volume's triangles in charts that are not retail's; Bad gets them...\n","""			// (the triangles whose links can touch the volume's: its own, their sharers and those one further, in the world's order)
			int m_nVol = -1; List<int> m_Places; int[] m_Mark;
			void _Near( int nVol ) {
				if( m_nVol == nVol ) return;
				m_nVol = nVol; m_Mark = new int[x.T.Count]; var S = new List<int>();
				for( int i = 0; i < x.T.Count; i++ ) if( x.T[i].Vol == nVol ) { m_Mark[i] = 1; S.Add( i ); }
				for( int r = 0; r < 3; r++ ) foreach( int i in S.ToList() ) foreach( int j in To[i] ) if( m_Mark[j] == 0 ) { m_Mark[j] = 1; S.Add( j ); }
				// (whole materials change places only among themselves: the places marked are those of the volume's materials and the others' own)
				m_Places = S.OrderBy( i => i ).ToList();
			}
			// The volume's triangles in charts that are not retail's; Bad gets them...
""")
rep("""				var T = x.T; int n = T.Count;
				for( int i = 0; i < n; i++ ) { Found[i] = 0; E[i][0] = E[i][1] = E[i][2] = -1; }
				var L = new List<int>();
				for( int p = 0; p < n; p++ ) {
""","""				var T = x.T; _Near( nVol );
				foreach( int i in m_Places ) { Found[Order[i]] = 0; E[Order[i]][0] = E[Order[i]][1] = E[Order[i]][2] = -1; }
				var L = new List<int>();
				foreach( int p in m_Places ) {
""")
rep("if( Pos[to[q]] > p ) { int z","if( Pos[to[q]] > p && m_Mark[to[q]] != 0 ) { int z")
rep("				for( int p = 0; p < n; p++ ) {\n					int i = Order[p]; if( T[i].Vol != nVol","				foreach( int p in m_Places ) {\n					int i = Order[p]; if( T[i].Vol != nVol")
rep("			public int At( int i ) { return Pos[i]; }\n","""			public int At( int i ) { return Pos[i]; }
			// (a material's triangles in another order, tried before its lists are asked)
			public void PutAs( Mat m, List<int> M ) { var Was = m.M; m.M = M; Put( m ); m.M = Was; }
""")
a=s.index("					var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepW"); b=s.index("					if( nOff == 0 ) break;\n				}\n				Bad.Clear();")
s=s[:a]+'''					bool bSame = !m.Two && m.Mine.Any( l => l.T.Contains( a ) && l.T.Contains( b ) ), bGot = false;
					for( int nWay = 0; nWay < 3 && !bGot; nWay++ ) {
						// (what the change would do to the links alone: b to a's place, a to b's, the two exchanged)
						var M2 = m.M.ToList(); int pa = M2.IndexOf( na ), pb = M2.IndexOf( nb ); if( pa > pb ) break;
						if( nWay == 0 ) { M2.RemoveAt( pb ); M2.Insert( pa, nb ); } else if( nWay == 1 ) { M2.RemoveAt( pa ); M2.Insert( pb, na ); } else { M2[pa] = nb; M2[pb] = na; }
						Lk.PutAs( m, M2 ); int nCast = Lk.Off( nVol, Of, null ); Lk.Put( m );
						if( nCast >= nOff ) continue;
						var Keep = m.Mine.Select( l => Tuple.Create( l.P, l.K ) ).ToList(); var KeepW = m.Wish.ToList(); var KeepM = m.M; int nF = m.Forced, nB = m.BackForced, nMv = m.Y.Moved; Page KeepE = m.End;
						for( int nTurn = 0; nTurn < (bSame && nWay < 2 ? 3 : 1) && !bGot; nTurn++ ) {
							bool bDone = true;
							if( !bSame ) m.Wish.Add( Tuple.Create( nb, na ) );
							else {
								LJ L = m.Mine.First( l => l.T.Contains( a ) && l.T.Contains( b ) );
								int p = L.K.FindIndex( k => L.T[k] == a ), q = L.K.FindIndex( k => L.T[k] == b ); if( p < 0 || q < 0 || p > q ) break;
								var New = Enumerable.Range( 0, L.K.Count ).ToList(); int nAt = -1;
								if( nWay == 0 ) { New.RemoveAt( q ); New.Insert( p, q ); nAt = p; } else if( nWay == 1 ) { New.RemoveAt( p ); New.Insert( q, p ); nAt = q; } else { New[p] = q; New[q] = p; }
								bDone = _Try( L, New, nAt, nTurn );
							}
							if( !bDone ) continue;
							nSteps++;
							if( m.Run() && m.Forced + m.BackForced <= nF + nB ) {
								Lk.Put( m ); int nNow = Lk.Off( nVol, Of, null );
								if( nNow < nOff ) { nOff = nNow; bAny = bGot = true; break; }
							}
							for( int k = 0; k < Keep.Count; k++ ) { m.Mine[k].P = Keep[k].Item1; m.Mine[k].K = Keep[k].Item2; }
							m.Wish = KeepW.ToList(); m.M = KeepM; m.Forced = nF; m.BackForced = nB; m.Y.Moved = nMv; m.End = KeepE; Lk.Put( m );
						}
						if( !bSame ) break;
					}
'''+s[b:]
open(p,'w',encoding='utf-8',newline='').write(s)
