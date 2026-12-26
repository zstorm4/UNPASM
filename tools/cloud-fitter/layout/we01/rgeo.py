# rgeo.py vol [maxnodes]: retail chart sequence by replaying the skyline over retail's boxes only (DFS), with chart
# sections (min (material, back) of members) non-decreasing. -> rgeo_v<vol>.pkl: list of member lists in order
import sys,os,pickle,numpy as np; sys.path.insert(0,'tools')
from rorder import load,retail_groups,placement
from numpy.lib.stride_tricks import sliding_window_view as swv
from fsim2 import *
sys.setrecursionlimit(100000)
V=int(sys.argv[1]); MAXN=int(sys.argv[2]) if len(sys.argv)>2 else 2000000
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt')
TWO=set(m for (v,m),st in b.state.items() if v==V and st['B']) if os.environ.get('RELAX') else set()
W,H=PAGE[V]; mats=[m for (v,m) in b.mats if v==V]; vt=[t for t in b.T if t['vol']==V]
R=load('committed/pkp.csv',V); RC=[]
for g in retail_groups(R):
    g=sorted(g); rows=[R[i] for i in g]; (u,v,_,_),w,h=placement(rows,0.6)
    mem=[(vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in g]
    RC.append(dict(mem=mem,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),
        k=min((mats.index(x[0]),0 if x[0] in TWO else (1 if x[2] else 0)) for x in mem),first=g[0]))
RC.sort(key=lambda c:(c['k'],c['first']))
Top=np.zeros(W,dtype=np.int64); left=list(range(len(RC))); seq=[]; nodes=[0]; best=[[]]; curk=[(0,0)]
def dfs():
    nodes[0]+=1
    if len(seq)>len(best[0]): best[0]=list(seq)
    if nodes[0]>MAXN: return False
    if not left: return True
    cache={}
    for k in list(left):
        c=RC[k]
        if c['k']<curk[-1]: continue
        if c['w'] not in cache: m=swv(Top,c['w']).max(1); x=int(np.argmin(m)); cache[c['w']]=(x,int(m[x]))
        if cache[c['w']]==(c['U'],c['V']):
            old=Top[c['U']:c['U']+c['w']].copy(); Top[c['U']:c['U']+c['w']]=c['V']+c['h']; left.remove(k); seq.append(k); curk.append(c['k'])
            if dfs(): return True
            Top[c['U']:c['U']+c['w']]=old; seq.pop(); left.append(k); left.sort(); curk.pop()
    return False
ok=dfs(); s=seq if ok else best[0]
print('vol',V,'charts',len(RC),'replay ok',ok,len(s),'nodes',nodes[0])
SQ=[RC[k]['mem'] for k in s]
turn=set()
if TWO:
    pos={}
    for n,mem in enumerate(SQ):
        for x in mem: pos[x]=n
    for m in TWO:
        for t in b.state[(V,m)]['F']:
            if pos.get((m,t,True),1e9)<pos.get((m,t,False),1e9): turn.add((m,t))
    print('turns',sorted(turn))
pickle.dump(SQ,open(os.environ.get('OUT','rgeo_v%d.pkl'%V),'wb')); pickle.dump(turn,open(os.environ.get('OUT','rgeo_v%d.pkl'%V)+'.turn','wb'))
