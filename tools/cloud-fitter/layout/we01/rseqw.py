# rseqw.py vol [maxnodes]: retail chart order for one volume by replaying the skyline over retail's chart boxes, with
# a seed per chart whose flood (our links, over triangles not yet taken) is exactly retail's chart, and seed
# sections (material, front/back) monotone. Members must not sit in an earlier section than their seed.
# -> rseq_v<vol>.pkl : (seq list of dict(seed,mem,U,V,w,h,key), leftovers)
import sys,pickle,numpy as np; sys.path.insert(0,'tools')
from rorder import load,retail_groups,placement
from fsim2 import *; import fastnb,rep
from numpy.lib.stride_tricks import sliding_window_view as swv
sys.setrecursionlimit(100000)
vol=int(sys.argv[1]); MAXN=int(sys.argv[2]) if len(sys.argv)>2 else 300000
W,H=PAGE[vol]; L=0.6
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); fastnb.install(b)
T=b.build(b.state); E=rep.neighbours(T); vt=[i for i,t in enumerate(T) if t['vol']==vol]
mo=[m for (v,m) in b.mats if v==vol]
def key(i): return (mo.index(T[i]['mat']),1 if T[i]['back'] else 0)
R=load('committed/pkp.csv',vol); assert len(R)==len(vt)
G=retail_groups(R); C=[]
for g in G:
    g=sorted(g); rows=[R[i] for i in g]
    (u,v,du,dv),w,h=placement(rows,L)
    C.append(dict(mem=[vt[i] for i in g],U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),first=vt[g[0]],spread=(du,dv)))
C.sort(key=lambda c:c['first'])
print('retail charts',len(C),'bad spread',sum(1 for c in C if max(c['spread'])>0.05))
taken=set()
def flood(s0):
    n0=T[s0]['N']; ax=rep.axis(n0); got={s0}; st=[s0]
    while st:
        k=st.pop()
        for j in E[k]:
            if j<0 or j in got or j in taken or T[j]['vol']!=vol: continue
            n=T[j]['N']
            if not sum(a*q for a,q in zip(n0,n))>0.9 or rep.axis(n)!=ax: continue
            got.add(j); st.append(j)
    return got
def seedof(c,cur):
    mem=set(c['mem']); kmin=min(key(i) for i in mem)
    if kmin<cur: return None
    for s0 in sorted(mem):
        if key(s0)==kmin and flood(s0)==mem: return s0
    return None
Top=np.zeros(W,dtype=np.int64); left=list(range(len(C))); seq=[]; nodes=[0]; best=[[]]; curk=[(0,0)]
def place(w):
    m=swv(Top,w).max(1); x=int(np.argmin(m)); return x,int(m[x])
def dfs():
    nodes[0]+=1
    if len(seq)>len(best[0]): best[0]=list(seq)
    if nodes[0]>MAXN: return False
    if not left: return True
    cache={}; tried=0
    cand=sorted(left,key=lambda k:min(key(i) for i in C[k]['mem']))
    for k in cand:
        c=C[k]
        if c['w'] not in cache: cache[c['w']]=place(c['w'])
        at,bb=cache[c['w']]
        if at==c['U'] and bb==c['V']:
            sd=seedof(c,curk[-1])
            if sd is None: continue
            c['seed']=sd; c['key']=key(sd); taken.update(c['mem'])
            old=Top[at:at+c['w']].copy(); Top[at:at+c['w']]=bb+c['h']; left.remove(k); seq.append(k); curk.append(c['key'])
            if dfs(): return True
            taken.difference_update(c['mem']); seq.pop(); left.append(k); Top[at:at+c['w']]=old; curk.pop()
            tried+=1
            if tried>3: return False
    return False
ok=dfs(); seq=seq if ok else best[0]; print('replay ok',ok,len(seq),'of',len(C),'nodes',nodes[0])
lf=[k for k in range(len(C)) if k not in seq]
for k in lf[:15]:
    c=C[k]; print(' left first',c['first'],T[c['first']]['mat'],T[c['first']]['id'],'n',len(c['mem']),'at',c['U'],c['V'],c['w'],c['h'],'keys',sorted(set(key(i) for i in c['mem'])))
pickle.dump(([C[k] for k in seq],[C[k] for k in lf]),open('rseq_v%d.pkl'%vol,'wb'))
