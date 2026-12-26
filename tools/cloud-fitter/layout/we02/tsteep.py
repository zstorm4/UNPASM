# tsteep.py vol mat out.pkl init.pkl [rounds]: steepest ascent on (prefix, sets) over the full single-move neighbourhood:
# move any front / back to any position (back with any rotation), any back rotation pair; first improving move taken.
import sys,os,pickle,random,time,copy,itertools; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
V=int(sys.argv[1]); M=sys.argv[2]; out=sys.argv[3]
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); nb=fastnb.install(b)
loc=Local(b,nb,[(V,M)]); R=loc.R[V]
cur=pickle.load(open(sys.argv[4],'rb'))[(V,M)]
def score(s):
    S=dict(b.state); S[(V,M)]=s; (tot,pre),d=loc.score(S); return (pre,tot)
best=score(cur); print('init',best,flush=True); t0=time.time()
def neigh(s):
    n=len(s['F']); out=[]
    for i in range(n):
        for p in range(n):
            if p==i: continue
            x=copy.deepcopy(s); t=x['F'].pop(i); x['F'].insert(p,t); out.append(x)
    for i in range(n):
        for p in range(n):
            for r in range(3):
                x=copy.deepcopy(s); t,_=x['B'].pop(i); x['B'].insert(p,(t,r)); out.append(x)
    for i,j in itertools.combinations(range(n),2):
        for ri in range(3):
            for rj in range(3):
                x=copy.deepcopy(s); x['B'][i]=(x['B'][i][0],ri); x['B'][j]=(x['B'][j][0],rj); out.append(x)
    random.shuffle(out); return out
random.seed(1)
while best[0]<len(R):
    imp=False
    for x in neigh(cur):
        sc=score(x)
        if sc>best: cur=x; best=sc; imp=True; print(round(time.time()-t0),best,flush=True); break
    if not imp: break
print('END',best,'of',len(R),cur)
pickle.dump({(V,M):cur},open(out,'wb'))
