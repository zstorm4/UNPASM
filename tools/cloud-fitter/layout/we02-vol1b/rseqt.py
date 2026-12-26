# rseqd.py pkx vol W H L [mode]: retail chart order replay (like rseqf) with layout constraints:
# materials in order; within a two-sided material, charts holding only backs come after every chart holding a front
# (mode 'turn': a pair may be turned, i.e. its back counts as the front, chosen on the fly). -> tools/rseqd_v<vol>.pkl
import sys,pickle,numpy as np,collections; sys.path.insert(0,'tools')
from rorder import *
from numpy.lib.stride_tricks import sliding_window_view as swv
sys.setrecursionlimit(100000)
vol=int(sys.argv[2]); W,H=int(sys.argv[3]),int(sys.argv[4]); L=float(sys.argv[5])
R=load(sys.argv[1],vol); G=retail_groups(R); C=[]
mats=[]; [mats.append(r['material']) for r in R if r['material'] not in mats]
for g in G:
    g=sorted(g); rows=[R[i] for i in g]
    (u,v,_,_),w,h=placement(rows,L)
    ms=set(r['material'] for r in rows)
    TURN=set(int(x) for x in sys.argv[7].split(',')) if len(sys.argv)>7 else set()
    TM=sys.argv[6] if len(sys.argv)>6 else None
    isf=lambda r: (r['back']=='0')!=(r['material']==TM and int(r['triangle']) in TURN)
    C.append(dict(g=g,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),first=g[0],
        mat=min(mats.index(m) for m in ms),mats=ms,front=any(isf(r) for r in rows),back=any(not isf(r) for r in rows)))
C.sort(key=lambda c:c['first'])
nfront=collections.Counter(c['mat'] for c in C if c['front'])
Top=np.zeros(W,dtype=np.int64); left=list(range(len(C))); seq=[]; nodes=[0]; curm=[0]; fdone=collections.Counter(); best=[[]]
def place(w):
    m=swv(Top,w).max(1); x=int(np.argmin(m)); return x,int(m[x])
def ok(c):
    if c['mat']<curm[-1]: return False
    if not c['front'] and fdone[c['mat']]<nfront[c['mat']]: return False
    return True
def dfs():
    nodes[0]+=1
    if len(seq)>len(best[0]): best[0]=list(seq)
    if nodes[0]>60000: return False
    if not left: return True
    cache={}; tried=0
    for k in list(left):
        c=C[k]
        if not ok(c): continue
        if c['w'] not in cache: cache[c['w']]=place(c['w'])
        at,b=cache[c['w']]
        if at==c['U'] and b==c['V']:
            old=Top[at:at+c['w']].copy(); Top[at:at+c['w']]=b+c['h']; left.remove(k); seq.append(k); curm.append(c['mat']); fdone[c['mat']]+=c['front']
            if dfs(): return True
            seq.pop(); left.append(k); left.sort(); Top[at:at+c['w']]=old; curm.pop(); fdone[c['mat']]-=c['front']
            tried+=1
            if tried>6: return False
    return False
r=dfs(); s=seq if r else best[0]; print('replay ok',r,len(s),'of',len(C),'nodes',nodes[0])
if not r:
    k=len(s); print('stuck after',k,'placed; next retail-eligible charts:')
    # show charts that would fit at current skyline (ignoring constraints) after best prefix
    Top[:]=0
    for q in s:
        c=C[q]; Top[c['U']:c['U']+c['w']]=c['V']+c['h']
    for q in range(len(C)):
        if q in s: continue
        c=C[q]; at,b=place(c['w'])
        if (at,b)==(c['U'],c['V']): print('  fits',q,'mat',mats[c['mat']],'front',c['front'],'back',c['back'],[ (R[i]['material'],R[i]['triangle'],R[i]['back']) for i in c['g']][:6])
pickle.dump(([C[k] for k in s],C),open('tools/rseqt_v%d.pkl'%vol,'wb'))
