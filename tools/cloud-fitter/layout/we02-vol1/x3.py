import sys,pickle,copy,collections; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
V=1; M='14'; F=list(st[(V,M)]['F'])
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]
G=list(range(int(sys.argv[1].split('-')[0]),int(sys.argv[1].split('-')[1])+1)); sd=int(sys.argv[2])
seed=T[ch[f][0]]['id'][0]; p=F.index(seed)
blk=[sd]+[x for x in G if x!=sd]; rest=[x for x in F if x not in blk]; q=p-sum(1 for x in F[:p] if x in blk); nF=rest[:q]+blk+rest[q:]
for rnd in range(6):
    s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=nF); r,d2,T2=e.evaluate(s2,[V],strict=False); f2,ch2,per2=d2[V]
    mem=[T2[i]['id'][0] for i in ch2[f]]
    print(rnd,r,f2,'chart f',per2[f],sorted(mem),'| next',per2[f+1],sorted(T2[i]['id'][0] for i in ch2[f+1])[:12])
    ex=[x for x in mem if x not in G]
    if not ex: break
    nF=[x for x in nF if x not in ex]+ex
