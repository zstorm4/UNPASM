# rseqd2.py vol W H L : retail chart order by replaying the skyline, with duplicate-geometry charts split into copies:
# copy 0 keeps the master texels pkx shows, the other copies ("phantoms", same box) go wherever the replay needs a chart of
# that box that overlaps no known retail box. -> tools/rseq_v<vol>.pkl (same format) and tools/alt_v<vol>.pkl
# (key (mat,tri,back) -> list of texel shifts (du,dv) of its other copies).
import sys,pickle,collections,numpy as np,time; sys.path.insert(0,'tools')
from rorder import *
from numpy.lib.stride_tricks import sliding_window_view as swv
sys.setrecursionlimit(100000)
vol=int(sys.argv[1]); W,H=int(sys.argv[2]),int(sys.argv[3]); L=float(sys.argv[4]); NODES=int(sys.argv[5]) if len(sys.argv)>5 else 20000
R=load('committed/pkx.csv',vol); G=retail_groups(R)
def gkey(r):
    pts=[tuple(round(r['P'][3*c+q],2) for q in range(3)) for c in range(3)]
    o=sorted(range(3),key=lambda j:pts[j]); return (tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
C=[]; nsplit=0
for g in G:
    g=sorted(g); rows=[R[i] for i in g]
    (u,v,_,_),w,h=placement(rows,L)
    ks=collections.defaultdict(list)
    for i in g: ks[gkey(R[i])].append(i)
    mult=set(len(x) for x in ks.values())
    if len(mult)==1 and min(mult)>1:
        k=min(mult); nsplit+=1
        for j in range(k):
            part=sorted(x[j] for x in ks.values())
            (u2,v2,_,_),w2,h2=placement([R[i] for i in part],L)
            C.append(dict(g=part,U=int(round(u2)) if j==0 else None,V=int(round(v2)) if j==0 else None,w=min(max(w2,6),W),h=min(max(h2,6),H),first=part[0],ph=j>0,U0=int(round(u2)),V0=int(round(v2))))
    elif max(mult)>1:
        print('partial dup group',g[:6],dict(collections.Counter(len(x) for x in ks.values())))
        base=sorted(x[0] for x in ks.values()); (u2,v2,_,_),w2,h2=placement([R[i] for i in base],L)
        C.append(dict(g=base,U=int(round(u2)),V=int(round(v2)),w=min(max(w2,6),W),h=min(max(h2,6),H),first=base[0],ph=False))
        k=max(mult)
        for j in range(1,k):
            part=sorted(x[j] for x in ks.values() if len(x)>j)
            (u2,v2,_,_),w2,h2=placement([R[i] for i in part],L)
            C.append(dict(g=part,U=None,V=None,w=min(max(w2,6),W),h=min(max(h2,6),H),first=part[0],ph=True,U0=int(round(u2)),V0=int(round(v2))))
    else:
        C.append(dict(g=g,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),first=g[0],ph=False))
import os
DM=pickle.load(open('dupmu.pkl','rb')) if os.path.exists('dupmu.pkl') else {}
def dkey(r):
    pts=[tuple(round(r['P'][3*c+q],2) for q in range(3)) for c in range(3)]
    o=sorted(range(3),key=lambda j:pts[j]); return (str(vol),tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1))),o
nres=0
for c in C:
    if not c['ph']: continue
    sh=None
    for i in c['g']:
        k,o=dkey(R[i]); P=DM.get(k)
        if not P or len(P)<2: continue
        cur=tuple((float(R[i]['mu%d'%j]),float(R[i]['mv%d'%j])) for j in o)
        alts=[p for p in P if max(abs(p[n][0]-cur[n][0])+abs(p[n][1]-cur[n][1]) for n in range(3))>1]
        if alts: sh=(round(alts[0][0][0]-cur[0][0]),round(alts[0][0][1]-cur[0][1])); break
    if sh is not None:
        c['U'],c['V']=c['U0']+sh[0],c['V0']+sh[1]; c['ph']=False; nres+=1
        if c['U']+c['w']>W: c['w']=W-c['U']
print('phantoms resolved from probes',nres)
C.sort(key=lambda c:c['first'])
MO={}
for r in R: MO.setdefault(r['material'],len(MO))
for c in C: c['mat']=min(MO[R[i]['material']] for i in c['g'])
curm=[0]
print('charts',len(C),'split groups',nsplit,'phantoms',sum(c['ph'] for c in C),flush=True)
occ=np.zeros((H+64,W),dtype=np.int32)
for c in C:
    if not c['ph']: occ[c['V']:c['V']+c['h'],c['U']:c['U']+c['w']]+=1
Top=np.zeros(W,dtype=np.int64); left=list(range(len(C))); seq=[]; nodes=[0]; best=[[]]
def place(w):
    m=swv(Top,w).max(1); x=int(np.argmin(m)); return x,int(m[x])
T0=time.time()
def dfs():
    nodes[0]+=1
    if len(seq)>len(best[0]): best[0]=list(seq)
    if nodes[0]>NODES: return False
    if not left: return True
    cache={}; tried=0; known=False
    for ph in (False,True):
        if ph and known: break
        for k in list(left):
            c=C[k]
            if c['ph']!=ph or c['mat']<curm[-1]: continue
            if c['w'] not in cache: cache[c['w']]=place(c['w'])
            at,b=cache[c['w']]
            if not ph:
                if not (at==c['U'] and b==c['V']): continue
                known=True
            else:
                if c['mat']>curm[-1]+1: continue
                if b+c['h']>H or occ[b:b+c['h'],at:at+c['w']].any(): continue
                c['U'],c['V']=at,b
            old=Top[at:at+c['w']].copy(); Top[at:at+c['w']]=b+c['h']; left.remove(k); seq.append(k); curm.append(c['mat'])
            if dfs(): return True
            seq.pop(); curm.pop(); left.append(k); left.sort(); Top[at:at+c['w']]=old
            if ph: c['U']=c['V']=None
            tried+=1
            if tried>3: return False
    return False
ok=dfs(); seq=seq if ok else best[0]; print('replay ok',ok,len(seq),'of',len(C),'nodes',nodes[0],round(time.time()-T0),flush=True)
# replay the best sequence again to fix phantom positions
Top[:]=0
for k in seq:
    c=C[k]; at,b=place(c['w'])
    if c['ph']: c['U'],c['V']=at,b
    Top[at:at+c['w']]=b+c['h']
lf=[k for k in range(len(C)) if k not in seq]; print('left',[(C[k]['first'],C[k]['U'],C[k]['V'],C[k]['w'],C[k]['h'],C[k]['ph']) for k in lf][:30]); seq=seq+lf
alt=collections.defaultdict(list)
for c in C:
    if c['ph'] and c['U'] is not None:
        du,dv=c['U']-c['U0'],c['V']-c['V0']
        gk=set(gkey(R[i]) for i in c['g'])
        for i in range(len(R)):
            if gkey(R[i]) in gk: alt[(R[i]['material'],int(R[i]['triangle']),R[i]['back']!='0')].append((du,dv))
print('phantoms placed',sum(1 for c in C if c['ph'] and c['U'] is not None))
pickle.dump(([C[k] for k in seq],C),open('tools/rseq_v%d.pkl'%vol,'wb')); pickle.dump(dict(alt),open('tools/alt_v%d.pkl'%vol,'wb'))
