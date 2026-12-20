# reach.py: how much of r33-c's score-point residual can lamp changes explain (linearized; upper bound)
import sys,re,math,collections,pickle,time,numpy as np,scipy.sparse as sp
from scipy.optimize import lsq_linear
sys.path.insert(0,'/home/user/work/we06/tune')
from PIL import Image
t0=time.time()
LD='/home/user/work/we06/tune/ownpert33c.ld'; BASE='/home/user/work/we06/tune/b33c.txt'; BK='/home/user/pasm/bakes/we06multi06/r33-c/'
MAPN=['0016','0026','0036','0046']; MAPI={n+'multi06':i for i,n in enumerate(MAPN)}; SIZES=[(256,256),(256,256),(256,512),(256,256)]
f=open(LD); names=f.readline().split()[2:]
contrib=collections.defaultdict(list); raw=[np.zeros((h,w,3)) for h,w in SIZES]; has=[np.zeros((h,w),bool) for h,w in SIZES]
for L in f:
    a=L.split(); m=MAPI.get(a[0]); u=int(a[1]); v=int(a[2])
    if m is None or u<0: continue
    has[m][v,u]=True
    for t in a[6:]:
        n,val=t.split(':'); x=np.array([float(q) for q in val.split('/')])
        if n=='sky': raw[m][v,u]+=x; continue
        j=int(n); contrib[j].append((m,v,u,x))
        if not names[j].startswith('q'): raw[m][v,u]+=x
print('parsed',time.time()-t0,file=sys.stderr)
GSRC=[];BM=[]
for i in range(4):
    h,w=SIZES[i]
    r=np.clip(np.round(raw[i]+2.55),0,255).astype(np.int64); r[~has[i]]=0; r[has[i]&(r.sum(2)==0)]=[1,0,0]
    src=np.where(has[i],np.arange(h*w).reshape(h,w),-1); cur=r.copy(); cs=src.copy()
    for it in range(9):
        old=cur.copy(); olds=cs.copy(); empty=(old.sum(2)==0); filled=~empty; got=np.zeros((h,w),bool)
        for dx,dy in ((-1,0),(1,0),(0,-1),(0,1)):
            nb=np.zeros_like(old); nbs=-np.ones((h,w),int); nbf=np.zeros((h,w),bool)
            ys=slice(max(0,dy),h+min(0,dy)); yd=slice(max(0,-dy),h+min(0,-dy)); xs=slice(max(0,dx),w+min(0,dx)); xd=slice(max(0,-dx),w+min(0,-dx))
            nb[yd,xd]=old[ys,xs]; nbs[yd,xd]=olds[ys,xs]; nbf[yd,xd]=filled[ys,xs]
            take=empty&~got&nbf; cur[take]=nb[take]; cs[take]=nbs[take]; got|=take
    GSRC.append(cs); BM.append(cur.sum(2)>0)
TG=[np.array(Image.open(BK+'tga/%smulti06.tga'%n).convert('RGB')).astype(float) for n in MAPN]
rows=pickle.load(open('rows33.pkl','rb'))
# point sampling matrices
npt=len(rows)*4; PM=[sp.lil_matrix((npt,h*w)) for h,w in SIZES]
k=0; tgt=[]; ptmap=[]
for r in rows:
    for s in r['S']:
        for y,x,wt in s['tb']: PM[r['b']][k,y*SIZES[r['b']][1]+x]+=wt
        tgt.append(s['r']-s['o']); ptmap.append(r['b']); k+=1
PM=[p.tocsr() for p in PM]; tgt=np.array(tgt); ptmap=np.array(ptmap)
live=[(TG[i]>20)&(TG[i]<250) for i in range(4)]
def colmaps(entries,scale=1.0):
    bym=collections.defaultdict(list)
    for m,v,u,x in entries: bym[m].append((v,u,x))
    pts=np.zeros((npt,3))
    for m,l in bym.items():
        h,w=SIZES[m]; d=np.zeros((h,w,3))
        for v,u,x in l: d[v,u]+=x*scale
        cs=GSRC[m]; flat=d.reshape(-1,3); gd=np.where((cs>=0)[:,:,None],flat[np.maximum(cs,0)],0)
        nz=BM[m]; acc=np.zeros((h,w,3)); cnt=np.zeros((h,w))
        for dx in (-1,0,1):
            for dy in (-1,0,1):
                yy=np.clip(np.arange(h)+dy,0,h-1); xx=np.clip(np.arange(w)+dx,0,w-1)
                acc+=gd[yy][:,xx]*nz[yy][:,xx][:,:,None]; cnt+=nz[yy][:,xx]
        bd=np.where(nz[:,:,None],acc/np.maximum(cnt,1)[:,:,None],0)*live[m]
        pts+=PM[m]@bd.reshape(-1,3)
    return pts
# lamps
base=[L.split() for L in open(BASE).read().splitlines() if not L.startswith('#') and len(L.split())>=13]
idx={n:i for i,n in enumerate(names)}
FIT=re.compile(r'^lm(fit|new)\d+$')
cols={}  # (name,kind,ch) -> point vector (npt*3 flattened over channel)
j=0
for a in base:
    t=int(a[1]); name=a[0]
    if t==3: j+=1; continue
    if name not in idx: j+=1; continue
    c0=colmaps(contrib.get(idx[name],[]))
    if np.abs(c0).max()<0.05: j+=1; continue
    for ch in range(3):
        v=np.zeros((npt,3)); v[:,ch]=c0[:,ch]; cols[(name,'s',ch)]=v
    if FIT.match(name):
        for p in ('x','y','z','r'):
            qn='q%d_%s'%(j,p)
            if qn in idx:
                cq=colmaps(contrib.get(idx[qn],[]))
                # finite difference: perturbed lamp contribution minus base
                cols[(name,p,-1)]=cq-c0
    j+=1
print('columns',len(cols),time.time()-t0,file=sys.stderr)
pickle.dump((cols,tgt,ptmap),open('reach_cols.pkl','wb'))
