p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
a='				if( Opt( "-objs" ) > 0 )'; assert s.count(a)==1
s=s.replace(a,'''				// (lab: -listof <out>: each source triangle's compiled list: segment, material, triangle, list)
				if( Opt( "-listof" ) > 0 ) { File.WriteAllLines( asArgs[Opt( "-listof" ) + 1], _Work( x ).SelectMany( a => a.T.Where( i => i >= 0 ).Select( i => string.Format( "{0} {1} {2} {3}", x.T[i].Seg, x.T[i].Mtl, x.T[i].Index, a.Key ) ) ) ); return 0; }
'''+a,1); open(p,'w',encoding='utf-8-sig',newline='').write(s)
