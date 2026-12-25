exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("if( Rng.Next( 3 ) == 0 ) Pr[k] += Rng.Next( 16 * nW ) - 8 * nW; m.Prio = Pr;","if( Rng.Next( 3 ) == 0 ) Pr[k] += Rng.Next( 16 * nW ) - 8 * nW;\n						// (or one list as a whole earlier or later than the other, by stretches)\n						if( nTry % 3 != 0 ) foreach( List<int> Lf in m.Fronts() ) { int nBy = 0, nRun = 0; foreach( int k in Lf ) { if( --nRun <= 0 ) { nRun = 1 + Rng.Next( nTry % 3 == 1 ? Lf.Count * 2 : 40 ); nBy = Rng.Next( 32 * m.Tris ) - 16 * m.Tris; } Pr[k] += nBy; } }\n						m.Prio = Pr;"),
("nTry < 12 && Mix.Count < s_nAlts * 3","nTry < 24 && Mix.Count < s_nAlts * 4"),
("				int nV0 = -1, nV = 0, nVBest","				{ int nNow; _Rank( x, ByVols(), Par, null, Rng, out nNow ); if( nNow == 0 && nC0 == 0 ) continue; }		// (they agree already)\n				int nV0 = -1, nV = 0, nVBest"),
])
