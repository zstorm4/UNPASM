# rseqf.py pkp vol W H L : retail chart order by replaying the skyline (numpy, greedy with small backtracking) -> tools/rseq_v<vol>.pkl
import sys,pickle,numpy as np; sys.path.insert(0,'tools')
from rorder import *
from numpy.lib.stride_tricks import sliding_window_view as swv
sys.setrecursionlimit(100000)
vol=int(sys.argv[2]); W,H=int(sys.argv[3]),int(sys.argv[4]); L=float(sys.argv[5])
R=load(sys.argv[1],vol); G=retail_groups(R); C=[]
for g in G:
    g=sorted(g); rows=[R[i] for i in g]
    (u,v,_,_),w,h=placement(rows,L)
    C.append(dict(g=g,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),first=g[0]))
C.sort(key=lambda c:c['first'])
Top=np.zeros(W,dtype=np.int64); left=list(range(len(C))); seq=[]; nodes=[0]; best=[[]]
def place(w):
    m=swv(Top,w).max(1); x=int(np.argmin(m)); return x,int(m[x])
def dfs():
    nodes[0]+=1
    if nodes[0]>200000: return False
    if len(seq)>len(best[0]): best[0]=list(seq)
    if not left: return True
    cache={}; tried=0
    for k in list(left):
        c=C[k]
        if c['w'] not in cache: cache[c['w']]=place(c['w'])
        at,b=cache[c['w']]
        if at==c['U'] and b==c['V']:
            old=Top[at:at+c['w']].copy(); Top[at:at+c['w']]=b+c['h']; left.remove(k); seq.append(k)
            if dfs(): return True
            seq.pop(); left.append(k); left.sort(); Top[at:at+c['w']]=old
            tried+=1
            if tried>3: return False
    return False
ok=dfs(); seq=best[0] if not ok else seq; print('replay ok',ok,len(seq),'of',len(C),'nodes',nodes[0])
lf=[k for k in range(len(C)) if k not in seq]; print('left',[(C[k]['first'],C[k]['U'],C[k]['V'],C[k]['w'],C[k]['h']) for k in lf]); seq=seq+lf
pickle.dump(([C[k] for k in seq],C),open('tools/rseq_v%d.pkl'%vol,'wb'))
