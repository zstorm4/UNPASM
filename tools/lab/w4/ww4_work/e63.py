exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("						if( V.Any( v => v == null ) ) { nNoCorner++;","""						if( V.Any( v => v == null ) ) {
							// (a corner whose piece pasm dropped as too thin: what the triangle's largest piece says of it, carried on to there in a straight line)
							double fBig = 0; ApeVert[] B = null; double[] e1 = null, e2 = null; foreach( long i in Pieces[n] ) { ApeVert[] t = { Vx( i, 0 ), Vx( i, 1 ), Vx( i, 2 ) }; double[] a = { (double)t[1].Pos.X - t[0].Pos.X, (double)t[1].Pos.Y - t[0].Pos.Y, (double)t[1].Pos.Z - t[0].Pos.Z }, b = { (double)t[2].Pos.X - t[0].Pos.X, (double)t[2].Pos.Y - t[0].Pos.Y, (double)t[2].Pos.Z - t[0].Pos.Z }; double x1 = a[1] * b[2] - a[2] * b[1], y1 = a[2] * b[0] - a[0] * b[2], z1 = a[0] * b[1] - a[1] * b[0], f = x1 * x1 + y1 * y1 + z1 * z1; if( f > fBig ) { fBig = f; B = t; e1 = a; e2 = b; } }
							for( int c = 0; c < 3 && B != null; c++ ) if( V[c] == null ) {
								double[] d = { (double)q[3 * c] - B[0].Pos.X, (double)q[3 * c + 1] - B[0].Pos.Y, (double)q[3 * c + 2] - B[0].Pos.Z }; double aa = e1.Zip( e1, ( g, h ) => g * h ).Sum(), bb = e2.Zip( e2, ( g, h ) => g * h ).Sum(), ab = e1.Zip( e2, ( g, h ) => g * h ).Sum(), da = d.Zip( e1, ( g, h ) => g * h ).Sum(), db = d.Zip( e2, ( g, h ) => g * h ).Sum(), D = aa * bb - ab * ab, s = (da * bb - db * ab) / D, r = (db * aa - da * ab) / D;
								Func<float, float, float, float> On = ( g0, g1, g2 ) => (float)(g0 + s * ((double)g1 - g0) + r * ((double)g2 - g0)); ApeVert v = _Vert( B[0] ); v.Pos = new Vec3( q[3 * c], q[3 * c + 1], q[3 * c + 2] ); v.Norm = new Vec3( On( B[0].Norm.X, B[1].Norm.X, B[2].Norm.X ), On( B[0].Norm.Y, B[1].Norm.Y, B[2].Norm.Y ), On( B[0].Norm.Z, B[1].Norm.Z, B[2].Norm.Z ) );
								for( int l = 0; l < 4; l++ ) { v.U[l] = On( B[0].U[l], B[1].U[l], B[2].U[l] ); v.V[l] = On( B[0].V[l], B[1].V[l], B[2].V[l] ); } v.R = Math.Max( 0, Math.Min( 1, On( B[0].R, B[1].R, B[2].R ) ) ); v.G = Math.Max( 0, Math.Min( 1, On( B[0].G, B[1].G, B[2].G ) ) ); v.B = Math.Max( 0, Math.Min( 1, On( B[0].B, B[1].B, B[2].B ) ) ); v.A = Math.Max( 0, Math.Min( 1, On( B[0].A, B[1].A, B[2].A ) ) ); V[c] = v; nCarried++;
							}
						}
						if( V.Any( v => v == null ) ) { nNoCorner++;"""),
("int nWhole = 0, nPar = 0, nNoCorner = 0;","int nWhole = 0, nPar = 0, nNoCorner = 0, nCarried = 0;"),
("left cut), {5} times no order all volumes share\", sWorld, Kinds.Count, nWhole, nPar - nNoCorner, nNoCorner, nCircles );","left cut; {6} corners carried on from a piece), {5} times no order all volumes share\", sWorld, Kinds.Count, nWhole, nPar - nNoCorner, nNoCorner, nCircles, nCarried );"),
])
