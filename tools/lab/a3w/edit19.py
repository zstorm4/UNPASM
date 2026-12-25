p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b,n=1):
	global s
	assert s.count(a)==n,(s.count(a),a[:70]);s=s.replace(a,b)
r("return (double)Math.Abs( x.U[0] - v[k].U[0] ) + Math.Abs( x.V[0] - v[k].V[0] ); } );","return (double)Math.Abs( x.U[0] - v[k].U[0] ) + Math.Abs( x.V[0] - v[k].V[0] ) + _Off( x.Pos, v[k].Pos ); } );")
r("Select( e => (double)Math.Abs( a.U[0] - e.U[0] ) + Math.Abs( a.V[0] - e.V[0] ) )","Select( e => (double)Math.Abs( a.U[0] - e.U[0] ) + Math.Abs( a.V[0] - e.V[0] ) + _Off( a.Pos, e.Pos ) )")
r("		static string _P( Vec3 p ) {","""		// (copies of a triangle stacked on it can differ in the last bits of a corner alone, and a chart turns on those: Corrosion volume 2
		// material 9, triangles 135 and 200)
		static double _Off( Vec3 a, Vec3 b ) { return 1000.0 * (Math.Abs( (double)a.X - b.X ) + Math.Abs( (double)a.Y - b.Y ) + Math.Abs( (double)a.Z - b.Z )); }
		static string _P( Vec3 p ) {""")
r("				// (of several on these corners the one with the source's texture coordinates)","				// (of several on these corners the one with the source's texture coordinates and exact place)") if s.count("				// (of several on these corners the one with the source's texture coordinates)") else None
open(p,'w',newline='\n').write(s)
