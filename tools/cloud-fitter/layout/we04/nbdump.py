# nbdump.py vol mat t1,t2,...: geometry, normals and links of given fronts
import sys; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
T=b.build(b.state); E=rep.neighbours(T)
lab=lambda i:'v%d %s:%d%s'%(T[i]['vol'],T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else '')
V=int(sys.argv[1]); M=sys.argv[2]; ids=[int(x) for x in sys.argv[3].split(',')]
idx={(t['vol'],t['mat'])+tuple(t['id']):i for i,t in enumerate(T)}
for t in ids:
    i=idx[(V,M,t,False)]
    print(i,lab(i),'P',[round(x,3) for x in T[i]['P']],'N',[round(x,3) for x in T[i]['N']])
    print('   E',[lab(j) if j>=0 else '-' for j in E[i]],' cand',sorted(nb.cand[(V,M,t,False)],key=lambda g:idx[g]))
