exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("					bool bCross = nOff > 0 && n > nMax / 2 && Mine.Count == 0;\n","""					bool bCross = nOff > 0 && n > nMax / 2 && Mine.Count == 0;
					// (nothing near this order: another of retail's orders for one of the lists, found from a start well shaken, and on from there)
					if( nOff > 0 && Mine.Count == 0 && n > nMax / 8 && n % (nMax / 40 + 1) == 0 ) {
						LJ b = Can[Rng.Next( Can.Count )]; int nBy = 4 << Rng.Next( 6 ); int[] AtB = new int[b.K.Count]; for( int z = 0; z < b.K.Count; z++ ) AtB[b.K[z]] = z * 4 + Rng.Next( nBy ); string sS; s_Open = null;
						List<int[]> Pb = _SolveUnits( b, Par, Cu, 300, Rng.Next( 1000000 ), out sS, k => AtB[k] ); s_Open = null;
						if( Pb != null && _Take( b, Pb ) ) { var S0 = St[b]; List<Unit> Ub = S0.Item1; int[] Ab = new int[b.K.Count]; for( int z = 0; z < b.K.Count; z++ ) Ab[b.K[z]] = z; int[] Cb = new int[Ub.Count]; bool bAll = true; for( int u = 0; u < Ub.Count && bAll; u++ ) { int c = 0; for( ; c < Ub[u].K.Count; c++ ) { bool h = true; for( int z = 0; z < Ub[u].K[c].Length && h; z++ ) { int k = Ub[u].K[c][z]; if( Ab[k] != Ab[Ub[u].K[c][0]] + z || b.P[Ab[k]][0] != b.L.In[k][Ub[u].R[c][z]] ) h = false; } if( h ) break; } if( c == Ub[u].K.Count ) bAll = false; else Cb[u] = c; }
							if( bAll ) { St[b] = Tuple.Create( Ub, Enumerable.Range( 0, Ub.Count ).OrderBy( u => Ab[Ub[u].K[Cb[u]][0]] ).ToArray(), Cb, S0.Item4 ); KoOf[b] = b.K.ToArray(); RoOf[b] = b.K.Select( ( k, z ) => Math.Max( 0, Array.IndexOf( b.L.In[k], b.P[z][0] ) ) ).ToArray(); nShook++; } }
					}
"""),
("nSumOk = 0; int nSteps = 0;","nSumOk = 0; int nSteps = 0, nShook = 0;"),
("{8} of them right)\", g.Key","{8} of them right, {10} other starts)\", g.Key"),
("nHits, nSumOk, Mine.Count );","nHits, nSumOk, Mine.Count, nShook );"),
])
