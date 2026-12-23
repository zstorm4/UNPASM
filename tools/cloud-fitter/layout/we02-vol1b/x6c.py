# x6.py chartidx block(a-b,..) shuffles statefiles: put block (shuffled) at the seed position of our chart chartidx (mat 14, vol 1)
import sys,pickle,random; sys.path.insert(0,'tools')
from eng import *
import canon
e=Eng(); b=e.b; st=dict(b.state); V=1; M='14'
K=int(sys.argv[1]); blk0=[]
for part in sys.argv[2].split(','):
    a,c=map(int,part.split('-')) if '-' in part else (int(part),int(part)); blk0+=list(range(a,c+1))
for p in sys.argv[4:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]; F=list(st[(V,M)]['F']); seed=T[ch[K][0]]['id'][0]; p=F.index(seed)
best=((f,r[V]),None)
random.seed(1)
for n in range(int(sys.argv[3])):
    blk=list(blk0)
    if n: random.shuffle(blk)
    rest=[x for x in F if x not in blk]; q=p-sum(1 for x in F[:p] if x in blk); nF=rest[:q]+blk+rest[q:]
    nF=canon.canonF(b,V,M,nF); s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=nF); r2,d2,T2=e.evaluate(s2,[V],strict=False); f2=d2[V][0]
    fsim.pack(T2,d2[V][1],V); wh=fsim.pack.wh[K]
    if (f2,r2[V])>best[0]: best=((f2,r2[V]),nF); print(n,f2,r2[V],'chart K',wh,' '.join('%d'%T2[i]['id'][0] for i in d2[V][1][K]),flush=True)
print('best',best[0])
if best[1]: pickle.dump({(V,M):dict(st[(V,M)],F=best[1])},open('runs/x6.pkl','wb'))
