# rseqc.py vol W H L : retail chart order by replaying the skyline, constrained so that our neighbour links can't
# make a chart's seed take a triangle of a chart that comes later (blockers placed first), seed materials monotone.
# -> tools/rseq_v<vol>.pkl (then rchart.py vol)
import sys,pickle,numpy as np; sys.path.insert(0,'tools')
from rorder import *
from fsim2 import *; import fastnb,rep
from numpy.lib.stride_tricks import sliding_window_view as swv
sys.setrecursionlimit(100000)
vol=int(sys.argv[2]); W,H=int(sys.argv[3]),int(sys.argv[4]); L=float(sys.argv[5])
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
ST=dict(b.state)
for p in sys.argv[6:]: ST.update(pickle.load(open(p,'rb')))
T=b.build(ST); E=rep.neighbours(T); gm={fastnb.gid(t):k for k,t in enumerate(T)}; vt=[gm[fastnb.gid(t)] for t in b.T if t['vol']==vol]
mo=[m for (v,m) in b.mats if v==vol]
R=load(sys.argv[1],vol); G=retail_groups(R); C=[]
for g in G:
    g=sorted(g); rows=[R[i] for i in g]
    (u,v,_,_),w,h=placement(rows,L)
    C.append(dict(g=g,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),first=g[0]))
C.sort(key=lambda c:c['first'])
of={}
for k,c in enumerate(C):
    for i in c['g']: of[vt[i]]=k
for k,c in enumerate(C):
    mem=[vt[i] for i in c['g']]; blk=set()
    for i in mem:
        for j in E[i]:
            if j<0 or T[j]['vol']!=vol or of[j]==k: continue
            if all(sum(a*q for a,q in zip(T[s]['N'],T[j]['N']))>0.9 and rep.axis(T[s]['N'])==rep.axis(T[j]['N']) for s in mem): blk.add(of[j])
    c['blk']=blk; c['mat']=mo.index(T[mem[0]]['mat'])
print('charts with blockers',sum(1 for c in C if c['blk']))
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
def seedof(c):
    mem=set(vt[i] for i in c['g'])
    for s0 in sorted(mem):
        if flood(s0)==mem: return s0
    return None
Top=np.zeros(W,dtype=np.int64); left=list(range(len(C))); seq=[]; nodes=[0]; best=[[]]; done=set(); curm=[0]
def place(w):
    m=swv(Top,w).max(1); x=int(np.argmin(m)); return x,int(m[x])
def dfs():
    nodes[0]+=1
    if len(seq)>len(best[0]): best[0]=list(seq)
    if nodes[0]>40000: return False
    if not left: return True
    cache={}; tried=0
    for k in list(left):
        c=C[k]
        if c['mat']<curm[-1]: continue
        if c['w'] not in cache: cache[c['w']]=place(c['w'])
        at,bb=cache[c['w']]
        if at==c['U'] and bb==c['V']:
            sd=seedof(c)
            if sd is None: continue
            c['seed']=sd; c['seedid']=(T[sd]['mat'],T[sd]['id'][0]); mem=[vt[i] for i in c['g']]; taken.update(mem)
            old=Top[at:at+c['w']].copy(); Top[at:at+c['w']]=bb+c['h']; left.remove(k); seq.append(k); done.add(k); curm.append(c['mat'])
            if dfs(): return True
            taken.difference_update(mem); seq.pop(); left.append(k); left.sort(); Top[at:at+c['w']]=old; done.discard(k); curm.pop()
            tried+=1
            if tried>3: return False
    return False
ok=dfs(); seq=seq if ok else best[0]; print('replay ok',ok,len(seq),'of',len(C),'nodes',nodes[0])
lf=[k for k in range(len(C)) if k not in seq]; print('left',[(C[k]['first'],C[k]['U'],C[k]['V'],C[k]['w'],C[k]['h']) for k in lf]); seq=seq+lf
pickle.dump(([C[k] for k in seq],C),open('tools/rseqc_v%d.pkl'%vol,'wb'))
