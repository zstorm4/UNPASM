p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
a='				s_bSay = bAll;\n'
assert a in s
s=s.replace(a,a+'''				if( Opt( "-twins" ) > 0 ) {
					// (lab: a compiled list's triangles and where each one's reverse lies)
					string[] asK = asArgs[Opt( "-twins" ) + 1].Split( '.' ); var Two = _Work( x ).Where( l => l.Key.StartsWith( asK[0] + "." + asK[1] + "." ) ).ToList();
					foreach( LJ l in Two ) for( int k = 0; k < l.L.Want.Count; k++ ) {
						Vec3[] p = l.L.Want[k].Select( i => l.L.Mesh.GetVertex( l.L.C.VB, i ).Pos ).ToArray(); string sAt = "";
						foreach( LJ l2 in Two ) for( int k2 = 0; k2 < l2.L.Want.Count; k2++ ) {
							Vec3[] q = l2.L.Want[k2].Select( i => l2.L.Mesh.GetVertex( l2.L.C.VB, i ).Pos ).ToArray();
							for( int r = 0; r < 3; r++ ) if( Enumerable.Range( 0, 3 ).All( c => { Vec3 d = q[(r + 3 - c) % 3]; return Math.Abs( d.X - p[c].X ) + Math.Abs( d.Y - p[c].Y ) + Math.Abs( d.Z - p[c].Z ) < 0.002; } ) ) sAt += " " + l2.Key + "[" + k2 + "] r" + r;
						}
						Console.WriteLine( "{0}[{1}] {2} v{3}: reverse{4}", l.Key, k, string.Join( " ", p.Select( v => string.Format( "({0:0.##},{1:0.##},{2:0.##})", v.X, v.Y, v.Z ) ) ), string.Join( ",", l.L.Want[k] ), sAt );
					}
					return 0;
				}
''',1)
open(p,'w',encoding='utf-8',newline='').write(s)
