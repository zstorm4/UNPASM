import sys,pickle,random; sys.path.insert(0,'tools')
from eng import *
import canon
e=Eng(); b=e.b; st=dict(b.state); V=1; M='14'
for p in sys.argv[1:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]; F=list(st[(V,M)]['F'])
s346=T[ch[346][0]]['id'][0]; s347=T[ch[347][0]]['id'][0]; print('seeds',s346,s347,'F pos',F.index(s346),F.index(s347))
best=((f,r[V]),None); random.seed(2)
B4=[104,105,106,107,108,109,447,448,449,450,451,452]
for n in range(int(os.environ.get('N','300'))):
    b4=list(B4); random.shuffle(b4) if n else None
    for where in (0,1,2,3):
        G=[x for x in F if x not in b4+[110,111,453,454]]
        # 110-geometry copies placed after the 346 seed (offset 'where'), 104 block at 347's old seed spot
        q=G.index(s346)+1+where; G=G[:q]+[110,111,453,454][: (2 if where%2 else 4)]+G[q:]
        if where%2: G=[x for x in G if x not in (453,454)]; q2=G.index(s346)+1; G=G[:q2]+[453,454]+G[q2:]
        k=G.index(next(x for x in F[F.index(s347):] if x in G)); nF=G[:k]+b4+G[k:]
        if sorted(nF)!=sorted(F): continue
        nF=canon.canonF(b,V,M,nF); s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=nF); r2,d2,T2=e.evaluate(s2,[V],strict=False)
        v=(d2[V][0] if d2[V][0] is not None else 10**6,r2[V])
        if v>best[0]: best=(v,nF); print(n,where,v,flush=True)
print('best',best[0])
if best[1]: pickle.dump({(V,M):dict(st[(V,M)],F=best[1])},open('runs/x8.pkl','wb'))
