exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _UnitsAll( World x,","""		// How many cut triangles' pieces do not lie in the list as the clipper files them...
		static int _NotHeld( LJ a, List<Unit> U ) {
			int[] At = new int[a.K.Count]; for( int p = 0; p < a.K.Count; p++ ) At[a.K[p]] = p; int n = 0;
			foreach( Unit u in U ) {
				if( u.Par < 0 ) continue; bool b = false;
				for( int c = 0; c < u.K.Count && !b; c++ ) { b = true; for( int z = 0; z < u.K[c].Length && b; z++ ) { int k = u.K[c][z]; if( At[k] != At[u.K[c][0]] + z || a.P[At[k]][0] != a.L.In[k][u.R[c][z]] ) b = false; } }
				if( !b ) n++;
			}
			return n;
		}
		static void _UnitsAll( World x,"""),
("				s_Open = null; if( _Wrong( a, a.P, true ) == 0 || a.K.Count > nMaxT ) continue;\n","				s_Open = null; if( a.K.Count > nMaxT ) continue; bool bWrong = _Wrong( a, a.P, true ) != 0; int nHeld = 0;\n				if( !bWrong ) { nHeld = _NotHeld( a, _Units( a, new Rule( a, a.L.In.ToArray() ), Par, Cu ) ); if( nHeld == 0 ) continue; }\n"),
("{3} triangles, {4} strips: {5}, {6:0.0} s ({7})\", sWorld,","{3} triangles, {4} strips{8}: {5}, {6:0.0} s ({7})\", sWorld,"),
("W.Elapsed.TotalSeconds, sSay );\n				if( P != null && _Take( a, P ) ) File","W.Elapsed.TotalSeconds, sSay, bWrong ? \"\" : \", right but for \" + nHeld + \" cut triangles\" );\n				if( P != null && _Take( a, P ) ) File"),
])
