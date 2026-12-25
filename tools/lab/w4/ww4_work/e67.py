exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("out string sSay, Func<int, int> RankOf = null ) {\n","out string sSay, Func<int, int> RankOf = null, Func<int, int> HardOf = null ) {\n"),
("			// (each packet's triangles still to come: none may be passed over)\n","""			// (HardOf: cut triangles that must keep an order among themselves, -1 the others: each one's place in it)
			int[] Hard = Enumerable.Repeat( -1, nU ).ToArray(); if( HardOf != null ) { int nH = 0; foreach( int u in Enumerable.Range( 0, nU ).Where( u => U[u].Par >= 0 && HardOf( U[u].K[0][0] ) >= 0 ).OrderBy( u => HardOf( U[u].K[0][0] ) ).ToList() ) Hard[u] = nH++; }
			// (each packet's triangles still to come: none may be passed over)
"""),
("int nNext = 0, n = 0; bool[] abIn = new bool[N];","int nNext = 0, n = 0, nHard = 0; bool[] abIn = new bool[N];"),
("						Unit u = U[Left[z]];\n","						Unit u = U[Left[z]]; if( Hard[Left[z]] > nHard ) continue;\n"),
("abIn[k] = true; O[n++] = Left[z];","abIn[k] = true; if( Hard[Left[z]] >= 0 ) nHard++; O[n++] = Left[z];"),
("Last[p] = -1; int nNext = 0; foreach( int u in O ) { nNext = Next( U[u], C[u], nNext, true ); if( nNext < 0 ) return false; } return true; };","Last[p] = -1; int nNext = 0, nHard = 0; foreach( int u in O ) { if( Hard[u] >= 0 && Hard[u] != nHard++ ) return false; nNext = Next( U[u], C[u], nNext, true ); if( nNext < 0 ) return false; } return true; };"),
("List<int[]> P = _SolveUnits( a, Par, Cu, 200, Rng.Next( 100000 ), out sSay, k => At[k] ); if( P != null ) _Take( a, P );","var HardAt = new Dictionary<int, int>(); foreach( int k in To ) if( !HardAt.ContainsKey( k ) ) HardAt[k] = RankF[-1L - Par[a.T[k]]];\n					List<int[]> P = _SolveUnits( a, Par, Cu, a.L.C.Strips.Count == 0 ? 2000 : 200, Rng.Next( 100000 ), out sSay, k => At[k], k => { int h; return HardAt.TryGetValue( k, out h ) ? h : -1; } ); if( P != null ) _Take( a, P );"),
])
