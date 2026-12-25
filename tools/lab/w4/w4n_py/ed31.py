p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
a="if( a == b ) break; int t = O[z];"; assert s.count(a)==1
s=s.replace(a,"if( a == b || (s_FixI.Contains( O[z] ) && s_FixI.Contains( O[z + 1] )) ) break; int t = O[z];")
s=s.replace("static int s_nSeedI = 7,","static HashSet<int> s_FixI = new HashSet<int>(); static int s_nSeedI = 7,",1)
s=s.replace('if( Opt( "-back" ) > 0 ) s_nBackI','if( Opt( "-fix" ) > 0 ) s_FixI = new HashSet<int>( asArgs[Opt( "-fix" ) + 1].Split( \',\' ).Select( int.Parse ) ); if( Opt( "-back" ) > 0 ) s_nBackI',1)
open(p,'w',encoding='utf-8-sig',newline='').write(s)
p='D:/unpasm-source/Output/meshwork/w4n/py/il2w.py'; s=open(p).read()
s=s.replace("	print('material'","	if '-cut' in sys.argv:\n		import collections; U={n for n,t in enumerate(T(A,w)) if tuple(sorted(t)) in {tuple(sorted(x)) for x in P}}; print(','.join(str(z) for z,x in enumerate(h) if x not in U)); continue\n	print('material'",1); open(p,'w').write(s)
