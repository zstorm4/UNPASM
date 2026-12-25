p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
a="Mine.Add( _AltOf( g, Ms ) ); if( s_nAlts < 2 || !SegWants( a0.Vol ) ) continue; }"
assert s.count(a)==1
s=s.replace(a,"Mine.Add( _AltOf( g, Ms ) ); if( s_nAlts < 2 || !SegWants( a0.Vol ) || (s_AltsOf != null && !s_AltsOf.Contains( g.Key )) ) continue; }")
a="		static int s_nAlts = 1,"; assert s.count(a)==1
s=s.replace(a,"		static HashSet<string> s_AltsOf;		// (-altsof <vol.material,...>: only these may take another order for a segment's average)\n"+a)
a='				if( Opt( "-alts" ) > 0 )'; assert s.count(a)==1
s=s.replace(a,'				if( Opt( "-altsof" ) > 0 ) s_AltsOf = new HashSet<string>( asArgs[Opt( "-altsof" ) + 1].Split( \',\' ) );\n'+a)
open(p,'w',encoding='utf-8-sig',newline='').write(s)
