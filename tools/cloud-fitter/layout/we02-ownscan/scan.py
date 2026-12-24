# scan.py: from the all-owners sim (ld/scan56.ld, OWNQ_ALL=1) every texel two or more triangles rasterize, each toucher's own
# raw light (shadows and bounce included), the current owner (first in source order); candidate moves "B before A" (same
# retail volume.material, so the same source material), each with the summed |texel - retail| change at the texels B would take.
# Writes ld/scan.pkl
import sys,re,math,pickle,collections,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import load_lmv
import os
D='/home/user/work/we02/swarm/ownQ/ld/'
R=os.environ.get('FC_R','')  # round prefix: '' = r56-d base, '2' = cand2 base
SCAN={'':'scan56','2':'scan2'}[R]; DATA={'':'/home/user/src/data/Worlds/we02multi02.txt','2':'/home/user/work/we02/swarm/ownQ/cand2/store/we02multi02.txt'}[R]
def key(c): return tuple(sorted(tuple(round(c[3*k+j]*100) for j in range(3)) for k in range(3)))
# visit index -> key, rank
VK={};VR={}
for l in open(D+SCAN+'_od.txt'):
    i,tex,r,c=l.rstrip('\n').split('\t'); c=[float(x) for x in c.split(',')]; VK[int(i)]=key(c); VR[int(i)]=int(r)
# retail ids by key (lightmapped)
IDK=collections.defaultdict(list); IDTEX={}
for l in open(D+'retail_ids.txt'):
    i,tex,L,c=l.rstrip('\n').split('\t')
    if L!='L': continue
    c=[float(x) for x in c.split(',')]; IDK[key(c)].append(i); IDTEX[i]=tex
# order sequence
toks=[]
for n,l in enumerate(open(DATA).read().split('\n')):
    if not l.startswith('#! order '): continue
    for t in l.split()[2:]:
        b,_,k=t.partition('+'); v,m,c,i=b.split('.'); k=int(k or 1)
        for j in range(k): toks.append('%s.%s.%s.%d'%(v,m,c,int(i)+j))
SEQ={t:p for p,t in enumerate(toks)}
print('order tokens',len(toks),'unique',len(SEQ))
# lmv tris by key, at place?
A,B,T=load_lmv('/home/user/pasm/bakes/we02multi02/r56-d/we02multi02.lmv')
LK=collections.defaultdict(list)
for t,(a,b,g,ua,ub) in enumerate(T): LK[key(g[3:12])].append(t)
atplace={}
for t,(a,b,g,ua,ub) in enumerate(T): atplace[t]=(a==b and np.abs(ua-ub).max()<1e-4)
def vis2id(vi):
    L=IDK.get(VK[vi]); return L[0] if L and len(L)==1 else None
def vis2lmv(vi):
    L=LK.get(VK[vi]); return L[0] if L and len(L)==1 else None
# samples
G=collections.defaultdict(list)
for line in open(D+SCAN+'.ld'):
    if line[0]=='#' or line.startswith('(vertex)'): continue
    p=line.split()
    if len(p)<7 or not p[6].startswith('T'): continue
    m=int(p[0][:3]); u=int(p[1]); v=int(p[2])
    if u<0: continue
    s=np.zeros(3)
    for it in p[7:]:
        n,val=it.split(':'); s+=[float(x) for x in val.split('/')]
    G[(m,u,v)].append((int(p[6][1:-1]),p[6][-1]=='f',s))
def tex(s):
    r=np.clip(np.floor(np.clip((s+2.55)/255,0,None)*255),0,255)  # (no 2-norm rescale: fine for a ranking)
    return np.maximum(r,16)
shared={k:v for k,v in G.items() if len(v)>1}
print('texels',len(G),'shared',len(shared))
# candidate moves
C=collections.defaultdict(lambda:[0,0.,[]])
nb=0
for (m,u,v),L in shared.items():
    own=[x for x in L if x[1]]
    if len(own)!=1: nb+=1; continue
    a=own[0]; ia=vis2id(a[0]); la=vis2lmv(a[0])
    if ia is None: continue
    ret=A[m][v,u] if (la is not None and atplace[la]) else None
    if ret is None: continue
    for b in L:
        if b[1]: continue
        ib=vis2id(b[0])
        if ib is None or ib.split('.')[:2]!=ia.split('.')[:2] or ia not in SEQ or ib not in SEQ: continue
        d=np.abs(tex(b[2])-ret).sum()-np.abs(tex(a[2])-ret).sum()
        c=C[(a[0],b[0])]; c[0]+=1; c[1]+=d; c[2].append((m,u,v))
print('texels with no single owner',nb)
rows=sorted(((v[1],k,v[0]) for k,v in C.items()))
print('candidate pairs',len(rows))
for g,(a,b),n in rows[:40]:
    print('gain %8.0f  texels %3d  owner vis %5d (lmv %s, %s) -> vis %5d (lmv %s, %s)  seq %d %d'%(g,n,a,vis2lmv(a),vis2id(a),b,vis2lmv(b),vis2id(b),SEQ[vis2id(a)],SEQ[vis2id(b)]))
pickle.dump({'C':dict((k,(v[0],v[1],v[2])) for k,v in C.items()),'VK':VK,'VR':VR,'SEQ':SEQ,'toks':toks},open(D+'scan%s.pkl'%R,'wb'))
pickle.dump(dict(shared),open(D+'shared%s.pkl'%R,'wb'))
