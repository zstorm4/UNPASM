# retail charts (from retail texels) + retail chart order (ord_nf.pkl mapped by geometry) -> ret.pkl
import sys,pickle,csv,collections,numpy as np; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
w=pickle.load(open(sys.argv[1],'rb'))
# geometry key of a row: sorted rounded corners + winding start
def gkey(P):
    c=[tuple(int(round(float(P[3*k+a])*1000)) for a in range(3)) for k in range(3)]
    m=min(range(3),key=lambda k:c[k]); return tuple(c[(m+k)%3] for k in range(3))
cur={gkey(w.P[i]):i for i in range(w.n)}
print('unique keys',len(cur),w.n)
nf={}
for r in csv.DictReader(open('/home/user/work/we07/sim/nf.csv')):
    P=[float(r['%s%d'%(a,c)]) for c in range(3) for a in 'xyz']
    nf[(int(r['vol']),int(r['material']),int(r['triangle']),int(r['back']))]=cur.get(gkey(P))
print('nf unmapped',sum(1 for v in nf.values() if v is None))
o=pickle.load(open('/home/user/work/we07/sim/ord_nf.pkl','rb'))
RET={}
for v,(ch,order) in o.items():
    L=[]
    for c in order:
        rows=[nf[(int(r['vol']),int(r['material']),int(r['triangle']),int(r['back']))] for r in ch[c]['rs']]
        L.append((frozenset(rows),ch[c]['U'],ch[c]['V'],ch[c]['w'],ch[c]['h']))
    RET[v]=L
    print(v,len(L),sum(len(x[0]) for x in L),(w.vol==v).sum())
pickle.dump(RET,open(sys.argv[2],'wb'))
