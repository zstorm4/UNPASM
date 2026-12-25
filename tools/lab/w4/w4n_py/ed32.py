p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
a="BadSeed = BadSeed, Req = Req, Begin = Pg,"; assert s.count(a)==1
s=s.replace(a,a+" Prio = s_bAsIs ? Enumerable.Range( 0, nTris ).ToArray() : null,")
a="		static HashSet<string> s_AltsOf;"; assert s.count(a)==1
s=s.replace(a,"		static bool s_bAsIs;		// (-asis: a material's two lists lie into each other as they do now, where the charts let them)\n"+a)
a='				if( Opt( "-altsof" ) > 0 )'; assert s.count(a)==1
s=s.replace(a,'				s_bAsIs = Opt( "-asis" ) > 0;\n'+a); open(p,'w',encoding='utf-8-sig',newline='').write(s)
