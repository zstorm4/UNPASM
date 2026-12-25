p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a[:70]);s=s.replace(a,b)
r("""					uint[] i = new uint[3];
					for( int c = 0; c < 3; c++ ) {
						int e = Enumerable.Range( 0, 3 ).FirstOrDefault( x => _P( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + x]].Pos ) == _P( p[c] ) );
""","""					uint[] i = new uint[3];
					// (the source's corners as one turn of the triangle, the other way round for a back: a sliver has two corners within a rounding
					// of each other, and matched one by one both took the same vertex: Corrosion volume 2 material 9, triangle 200)
					int[] anTo = _Turn( p, Enumerable.Range( 0, 3 ).Select( x => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + x]].Pos ).ToArray(), bTurn );
					for( int c = 0; c < 3; c++ ) {
						int e = anTo[c];
""")
a=s.index("		static int[] _Turned( Tuple<ListIn, int[]> h, ApeVert[] v ) {");b=s.index("\n		}\n",a)+5
s=s[:a]+"""		// Which of q's corners each of p's is, for the turn (or the turn of q reversed) that brings them nearest...
		static int[] _Turn( Vec3[] p, Vec3[] q, bool bReversed ) {
			int[] Best = null; double fBest = double.MaxValue;
			for( int r = 0; r < 3; r++ ) {
				int[] an = Enumerable.Range( 0, 3 ).Select( c => bReversed ? (r + 3 - c) % 3 : (r + c) % 3 ).ToArray();
				double f = Enumerable.Range( 0, 3 ).Sum( c => _Off( p[c], q[an[c]] ) );
				if( f < fBest ) { fBest = f; Best = an; }
			}
			return Best;
		}
		static int[] _Turned( Tuple<ListIn, int[]> h, ApeVert[] v ) {
			int[] t = h.Item2, an = _Turn( v.Select( x => x.Pos ).ToArray(), t.Select( i => h.Item1.Mesh.GetVertex( h.Item1.C.VB, i ).Pos ).ToArray(), false );
			return new[] { t[an[0]], t[an[1]], t[an[2]] };
		}
"""+s[b:]
# search: the source corner of each found face, also as one turn
r("for( int c = 0; c < 3; c++ ) i[c] = Old[nSrc * 3 + Array.IndexOf( L.In[nIn], P[k][c] )];","for( int c = 0; c < 3; c++ ) i[c] = Old[nSrc * 3 + Array.IndexOf( L.In[nIn], P[k][c] )];		// (vertex numbers: exact)")
open(p,'w',newline='\n').write(s)
