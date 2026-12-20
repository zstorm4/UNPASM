# tuner9.py: per-lamp single-channel (env CH=0/1/2) colour search scored through pasm's own compressor (oracle.py)
# usage: tuner8.py <ownpert.ld> <base lights> <bake dir> <out lights> [step]
import sys,os,re,math,collections,json,numpy as np
sys.path.insert(0,'/home/user/work/we06/tune')
from PIL import Image
import oracle
FT=float(os.environ.get("FT","3")); CH=int(os.environ.get('CH','2'))
ldf,basef,bake,outf=sys.argv[1:5]; STEP=float(sys.argv[5]) if len(sys.argv)>5 else 0.15
MAPN=['0016','0026','0036','0046']; MAPI={n+'multi06':i for i,n in enumerate(MAPN)}
SIZES=[(256,256),(256,256),(256,512),(256,256)]
f=open(ldf); names=f.readline().split()[2:]
contrib=collections.defaultdict(list); raw=[np.zeros((h,w,3)) for h,w in SIZES]; has=[np.zeros((h,w),bool) for h,w in SIZES]
for L in f:
    a=L.split(); m=MAPI.get(a[0]); u=int(a[1]); v=int(a[2])
    if m is None or u<0: continue
    has[m][v,u]=True
    for t in a[6:]:
        n,val=t.split(':'); x=np.array([float(q) for q in val.split('/')])
        if n=='sky': raw[m][v,u]+=x; continue
        j=int(n)
        if names[j].startswith('q'): continue
        contrib[j].append((m,v,u,x)); raw[m][v,u]+=x
# base pipeline (sim) for grow sources / blur masks / floor
from pipe import blur
GSRC=[];BM=[];P0=[]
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
def dmap(j):
    out={}
    bym=collections.defaultdict(list)
    for m,v,u,x in contrib.get(j,[]): bym[m].append((v,u,x))
    for m,l in bym.items():
        h,w=SIZES[m]; d=np.zeros((h,w,3))
        for v,u,x in l: d[v,u]=x
        cs=GSRC[m]; flat=d.reshape(-1,3); gd=np.where((cs>=0)[:,:,None],flat[np.maximum(cs,0)],0)
        nz=BM[m]; acc=np.zeros((h,w,3)); cnt=np.zeros((h,w))
        for dx in (-1,0,1):
            for dy in (-1,0,1):
                yy=np.clip(np.arange(h)+dy,0,h-1); xx=np.clip(np.arange(w)+dx,0,w-1)
                acc+=gd[yy][:,xx]*nz[yy][:,xx][:,:,None]; cnt+=nz[yy][:,xx]
        bd=np.where(nz[:,:,None],acc/np.maximum(cnt,1)[:,:,None],0)
        if np.abs(bd).max()>0.3: out[m]=bd
    return out
# actual uncompressed maps and geometry
TG=[np.array(Image.open(bake+'/tga/%smulti06.tga'%n).convert('RGB')).astype(float) for n in MAPN]
sys.argv=['x']; exec(open('/mnt/project-files/light-fitter-cloud/pasm-setup/lmv_score.py').read().split('for p in sys.argv')[0])
LA,LB,LT=load(bake+'/we06multi06.lmv')
LBa=[np.frombuffer(px,np.uint8).reshape(h,w,3).astype(int) for w,h,px in LB]
def bilw(m,u,v):
    h,w=SIZES[m]; X=u*w-.5; Y=v*h-.5; x0=math.floor(X); y0=math.floor(Y); fx=X-x0; fy=Y-y0; out=[]
    for dy in (0,1):
        for dx in (0,1):
            XX=min(max(x0+dx,0),w-1); YY=min(max(y0+dy,0),h-1); ww=(fx if dx else 1-fx)*(fy if dy else 1-fy)
            out.append((YY,XX,ww))
    return out
PTS=[]  # (tri, map b, taps, retail rgb)
for ti,(a,b,_,ua,ub) in enumerate(LT):
    for wt in B:
        u1=sum(wt[q]*ua[2*q] for q in range(3)); v1=sum(wt[q]*ua[2*q+1] for q in range(3))
        u2=sum(wt[q]*ub[2*q] for q in range(3)); v2=sum(wt[q]*ub[2*q+1] for q in range(3))
        PTS.append((ti,b,bilw(b,u2,v2),np.array(samp(LA[a],u1,v1))))
blkpts=collections.defaultdict(list)   # (map,by,bx) -> point indices
for pi,(ti,b,taps,x) in enumerate(PTS):
    for YY,XX,ww in taps: blkpts[(b,YY//4,XX//4)].append(pi)
def pterr(maps,pi):
    ti,b,taps,x=PTS[pi]; y=sum(ww*maps[b][YY,XX] for YY,XX,ww in taps); return ((y-x)**2).sum()
NP=len(PTS)
def total(maps): return sum(pterr(maps,i) for i in range(NP))
def score(maps):
    s=np.zeros(3)
    for ti,b,taps,x in PTS:
        y=sum(ww*maps[b][YY,XX] for YY,XX,ww in taps); s+=(y-x)**2
    return np.sqrt(s/NP).mean()
print('baseline score from bake maps %.4f'%score(LBa),file=sys.stderr)
# lamps
base=open(basef).read().splitlines()
lamps=[l.split()[0] for l in base if not l.startswith('#') and len(l.split())>=13 and l.split()[1]!='3']
idx={n:i for i,n in enumerate(names)}
D={}; FOOT={}
for n in lamps:
    if n not in idx: continue
    d=dmap(idx[n])
    if not d: continue
    D[n]=d; fp=set()
    for m,bd in d.items():
        ys,xs=np.nonzero(np.abs(bd[:,:,CH])>FT)
        for y,x in zip(ys,xs): fp.add((m,y//4,x//4))
    FOOT[n]=fp
print(len(D),'lamps with a footprint',file=sys.stderr)
# packs: greedy disjoint footprints (dilated by one block)
def dil(fp): return {(m,by+dy,bx+dx) for m,by,bx in fp for dy in (-1,0,1) for dx in (-1,0,1)}
order=sorted(D,key=lambda n:-len(FOOT[n])); packs=[]
for n in order:
    dn=dil(FOOT[n])
    for p in packs:
        if not (p['used']&dn): p['l'].append(n); p['used']|=dn; break
    else: packs.append({'l':[n],'used':set(dn)})
print(len(packs),'packs',[len(p['l']) for p in packs],file=sys.stderr)
def apply(changes):
    maps=[t.copy() for t in TG]
    for n,s in changes.items():
        for m,bd in D[n].items(): maps[m][:,:,CH]+=s*bd[:,:,CH]
    return [np.maximum(np.clip(np.round(mp),0,255),20) for mp in maps]
def localerr(maps,fp):
    pts=set()
    for k in fp: pts.update(blkpts.get(k,()))
    return sum(pterr(maps,i) for i in pts)
# baseline through the oracle (should equal the bake)
jobs=[]
for p in packs:
    for sgn in (+1,-1): jobs.append((p,sgn))
base_c=None; res={}
batch=[[t.astype(np.uint8) for t in TG]]
pending=[]
def run(batchsets,meta):
    out=oracle.compress(batchsets); return list(zip(meta,out))
results=[]
queue=[(None,0)]+jobs
while queue:
    chunk=queue[:4]; queue=queue[4:]
    sets=[];meta=[]
    for p,sgn in chunk:
        if p is None: sets.append([t.astype(np.uint8) for t in TG]); meta.append(None)
        else: sets.append([m.astype(np.uint8) for m in apply({n:math.log(1+sgn*STEP) if False else sgn*STEP for n in p['l']})]); meta.append((p,sgn))
    for mt,out in run(sets,meta):
        if mt is None: base_c=out; print('oracle baseline score %.4f'%score(out),file=sys.stderr); continue
        results.append((mt,out))
    print('done',len(results),'of',len(jobs),file=sys.stderr)
gain={}
for (p,sgn),out in results:
    for n in p['l']:
        e0=localerr(base_c,FOOT[n]); e1=localerr(out,FOOT[n])
        gain.setdefault(n,{})[sgn]=e0-e1
json.dump({n:g for n,g in gain.items()},open(outf+'.gain.json','w'))
# choose per lamp
ch={}
for n,g in gain.items():
    best=max(g,key=lambda s:g[s])
    if g[best]>0: ch[n]=best*STEP
print(len(ch),'lamps change; predicted gain in sum sq',sum(max(0,max(g.values())) for g in gain.values()),file=sys.stderr)
json.dump(ch,open(outf+'.ch.json','w'))
L=open(basef).read().split('\n')
for i,l in enumerate(L):
    t=l.split(' ')
    if t and t[0] in ch:
        f=1+ch[t[0]]; col=[float(t[9]),float(t[10]),float(t[11])]; it=float(t[12]); col[CH]*=f
        mx=max(col)
        if mx>1: col=[c/mx for c in col]; it*=mx
        t[9],t[10],t[11]=['%.4g'%c for c in col]; t[12]='%.6g'%it; L[i]=' '.join(t)
open(outf,'w').write('\n'.join(L))
# verify the combination through the oracle
comb=apply(ch); outc=oracle.compress([[m.astype(np.uint8) for m in comb]])[0]
print('combined predicted compressed score %.4f (baseline %.4f)'%(score(outc),score(base_c)),file=sys.stderr)
