p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def rep(a,b):
    global s
    assert s.count(a)==1,(s.count(a),a); s=s.replace(a,b)
rep("			int[] Pos, Order, Found; int[][] E;\n","""			int[] Pos, Order, Found; int[][] E;
			// (a needle has two corners within the hundredth of each other: which edge a sharer finds, and whether it finds one, hangs on the corner
			// each of the two begins with)
			bool[] Needle; public int[] Turn;
			bool _Match( int i, int j, out int nEi, out int nEj ) {
				const double EPS = 0.01; float[] p = x.T[i].P, r = x.T[j].P; int m = 0, a0 = 0, a1 = 0, b0 = 0, b1 = 0; nEi = nEj = 0;
				for( int c = 0; c < 3 && m < 2; c++ ) for( int d = 0; d < 3; d++ ) {
					int a = (Turn[i] + c) % 3, b = (Turn[j] + d) % 3;
					if( Math.Abs( (double)p[3 * a] - r[3 * b] ) < EPS && Math.Abs( (double)p[3 * a + 1] - r[3 * b + 1] ) < EPS && Math.Abs( (double)p[3 * a + 2] - r[3 * b + 2] ) < EPS ) { if( m == 0 ) { a0 = c; b0 = d; } else { a1 = c; b1 = d; } m++; break; }
				}
				if( m != 2 ) return false;
				// (pasm's names, two times one corner the third edge, put back on the corners as the source has them)
				Func<int, int, int, int> Edge = ( u, v, t ) => { int e = u + v == 1 ? 0 : u + v == 3 ? 1 : 2; return (e + t) % 3; };
				nEi = Edge( a0, a1, Turn[i] ); nEj = Edge( b0, b1, Turn[j] ); return true;
			}
""")
rep("				To = new int[n][]; Ei","				Turn = new int[n]; Needle = new bool[n];\n				for( int i = 0; i < n; i++ ) for( int a = 0; a < 3; a++ ) { int b = (a + 1) % 3; if( Enumerable.Range( 0, 3 ).All( k => Math.Abs( T[i].P[3 * a + k] - T[i].P[3 * b + k] ) < 0.021 ) ) Needle[i] = true; }\n				To = new int[n][]; Ei")
rep("						if( m != 2 ) continue;\n						t.Add( j );","						if( m != 2 && !((Needle[i] || Needle[j]) && m > 0) ) continue;\n						t.Add( j );")
rep("if( Found[i] >= 3 ) break; E[i][Ei[i][q]] = to[q]; Found[i]++; E[to[q]][Ej[i][q]] = i; Found[to[q]]++; }","if( Found[i] >= 3 ) break; int ei = Ei[i][q], ej = Ej[i][q]; if( (Needle[i] || Needle[to[q]]) && !_Match( i, to[q], out ei, out ej ) ) continue; E[i][ei] = to[q]; Found[i]++; E[to[q]][ej] = i; Found[to[q]]++; }")
rep("int i = m.First + m.M[k] + b * m.Tris, p = m.First + k + b * m.Tris; Pos[i] = p; Order[p] = i; }","int i = m.First + m.M[k] + b * m.Tris, p = m.First + k + b * m.Tris; Pos[i] = p; Order[p] = i; }\n				if( !m.Two ) foreach( LJ a in m.Mine ) for( int p = 0; p < a.K.Count; p++ ) { int i = a.T[a.K[p]]; if( i >= m.First && i < m.First + m.Tris ) Turn[i] = Math.Max( 0, Array.IndexOf( a.L.In[a.K[p]], a.P[p][0] ) ); }")
open(p,'w',encoding='utf-8',newline='').write(s)
