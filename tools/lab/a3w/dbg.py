p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
a="					if( nNow > nBest ) { nBest = nNow; Best = C; }\n";assert s.count(a)==1
s=s.replace(a,'					if( s_bSay ) Console.WriteLine( "  direct: cut {0}:{1} of {2} fronts: {3} are the source\'s, {4} edge-on", nA, s, nFronts, nNow, Edge.Count );\n'+a)
open(p,'w',newline='\n').write(s)
