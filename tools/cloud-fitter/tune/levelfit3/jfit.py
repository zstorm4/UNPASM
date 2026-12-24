# jfit.py: linearised whole-level lamp refit. Columns per fittable lamp: R/G/B scale, x/y/z move (steps), radius (10% steps), each with
# pasm's single shot scaled by the shooter texel's change. Rows: by-triangle points (score.py), lmmap texel proxy points, vrcolors rows.
# Model: pasm r52-c + P(sim delta), P = pasm's grow + 3x3 blur as a linear operator (floor/clip/rounding left out; checked by jverify).
import sys,os,pickle,time,numpy as np,scipy.sparse as sp
sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
t0=time.time()
BASE=sys.argv[1]; PERT=sys.argv[2]; DATA=sys.argv[3]; OUT=sys.argv[4]; CUR=sys.argv[5] if len(sys.argv)>5 and sys.argv[5]!='-' else BASE
PERTM=sys.argv[6] if len(sys.argv)>6 else None  # lampK: minus-step copies -> central differences + curvature flags
C=Ctx(); B0=LD(BASE); Bl=LD(CUR); Pl=LD(PERT)
if CUR!=BASE:
    R0=measures(C,B0,Bl,verbose=True); C.pas=R0['new']; C.tours=R0['tnew']; C.vb=R0['vnew']
bn=names(BASE); pn=names(PERT); jb=len(bn)-1; assert bn[jb]=='bounce'
pidx={n:i for i,n in enumerate(pn)}
# fittable lamps: lamp lines of the data file, not ambient, not reaching a placed object (pad) within radius + 4
lines=[l for l in open(DATA).read().split('\n')[1:] if l.strip() and not l.startswith('#')]
info={}
for l in lines:
    f=l.split(' ')
    if f[1] not in ('0','1'): continue
    p=np.array([float(f[2]),float(f[3]),float(f[4])]); r=float(f[8])
    info[f[0]]=dict(p=p,r=r,st=min(1.5,max(0.1,0.03*r)),pad=float(np.min(np.linalg.norm(PADS-p,axis=1)-r)))
fit=[n for n in info if info[n]['pad']>4 and n+'~x' in pidx]
frozen=[n for n in info if n not in fit]
print('fittable',len(fit),'frozen (near a placed object):',frozen)
# global texel index
off=np.cumsum([0]+[h*w for h,w in SIZES]); NT=off[-1]
# post operator per map
blocks=[]
for m,(h,w) in enumerate(SIZES):
    has=Bl.HAS[m]; ids=np.zeros((h,w,3),np.int64); ids[has,0]=np.arange(1,has.sum()+1); ids[has,1]=1
    G=grow(ids)[:,:,0]; nz=G>0; hidx=np.flatnonzero(has.reshape(-1))
    src=np.full(h*w,-1); src[nz.reshape(-1)]=hidx[G[nz]-1]
    rows=[];cols=[];cnt=np.zeros((h,w))
    Y,X=np.mgrid[0:h,0:w]
    for dx in (-1,0,1):
        for dy in (-1,0,1):
            yy=np.clip(Y+dy,0,h-1); xx=np.clip(X+dx,0,w-1); nb=(yy*w+xx); ok=nz&nz.reshape(-1)[nb]
            rows.append((Y*w+X)[ok]); cols.append(src[nb[ok]]); cnt+=nz.reshape(-1)[nb]
    rows=np.concatenate(rows); cols=np.concatenate(cols); val=1.0/cnt.reshape(-1)[rows]
    blocks.append(sp.csr_matrix((val,(rows,cols)),shape=(h*w,h*w)))
P=sp.block_diag(blocks,format='csr'); print('post op',P.nnz,'%.0fs'%(time.time()-t0))
# tap matrices
r_=[];c_=[];v_=[]
for i,(b,rb,rv) in enumerate(C.S.pts):
    for q,tp in enumerate(rb):
        for y,x,wt in tp: r_.append(i*4+q); c_.append(off[b]+y*SIZES[b][1]+x); v_.append(wt)
Ttri=sp.csr_matrix((v_,(r_,c_)),shape=(len(C.S.pts)*4,NT))
n=len(C.tMB); Ttex=sp.csr_matrix((C.tW.reshape(-1),(np.repeat(np.arange(n),4),(off[C.tMB][:,None]+C.tIDX).reshape(-1))),shape=(n,NT))
Mtri=(Ttri@P).tocsr(); Mtex=(Ttex@P).tocsr(); print('M',Mtri.nnz,Mtex.nnz,'%.0fs'%(time.time()-t0))
# per-light raw contributions (sparse texel vectors per channel) from an LD
def lightvecs(L,js):
    E=L.E; J_=E[:,3].astype(int); out={}
    order=np.argsort(J_,kind='stable'); Js=J_[order]; st=np.searchsorted(Js,js); en=np.searchsorted(Js,js,side='right')
    for j,a,b in zip(js,st,en):
        e=E[order[a:b]]; g=off[e[:,0].astype(int)]+e[:,1].astype(np.int64)*np.array(SIZES)[e[:,0].astype(int),1]+e[:,2].astype(np.int64)
        out[j]=(g,e[:,4:7])
    return out
def vvecs(L,js):
    V=L.VE; J_=V[:,1].astype(int); return {j:(V[J_==j,0].astype(int),V[J_==j,2:5]) for j in js}
pj=[pidx[n] for n in fit]+[pidx[n+s] for n in fit for s in ('~x','~y','~z','~r')]
PV=lightvecs(Pl,pj); PVv=vvecs(Pl,pj)
CURV={}
if PERTM:
    Pm=LD(PERTM); pmn={n:i for i,n in enumerate(names(PERTM))}
    mj=[pmn[n] for n in fit]+[pmn[n+s] for n in fit for s in ('~X','~Y','~Z','~R')]
    MV=lightvecs(Pm,mj); MVv=vvecs(Pm,mj)
bounce=lightvecs(Bl,[jb])[jb]
SHL=shooter(Bl,40); NXG=[off[t[0]]+t[1]*SIZES[t[0]][1]+t[2] for t in SHL[1:]]; SHROW=[];NXROW=[]
sh=SHL[0]; shg=off[sh[0]]+sh[1]*SIZES[sh[0]][1]+sh[2]; Rsh=sh[3]; print('shooter',sh[:3],Rsh)
nv=len(C.vret)
cols={c:[] for c in range(3)}; vcols={c:[] for c in range(3)}; labels=[]
def addcol(vec,vv,chan=None,scale=None):
    # vec: (g, rgb) raw delta; chan: only that channel
    for c in range(3):
        if chan is not None and c!=chan: cols[c].append(None); vcols[c].append(None); continue
        g,v=vec; cols[c].append((g,v[:,c])); vg,vvv=vv; vcols[c].append((vg,vvv[:,c]))
    labels.append(scale)
def diff(a,b):
    g=np.concatenate([a[0],b[0]]); v=np.concatenate([a[1],-b[1]]); u,inv=np.unique(g,return_inverse=True); s=np.zeros((len(u),3)); np.add.at(s,inv,v); return (u,s)
for n in fit:
    j=pidx[n]
    for c in range(3): addcol(PV[j],PVv[j],chan=c,scale=(n,'s',c))
    for s,k in (('~x','x'),('~y','y'),('~z','z'),('~r','r')):
        dp=diff(PV[pidx[n+s]],PV[j]); dpv=diff(PVv[pidx[n+s]],PVv[j])
        if PERTM:
            jm=pmn[n+s.upper()]; dm=diff(MV[jm],MV[pmn[n]]); dmv=diff(MVv[jm],MVv[pmn[n]])
            # central difference (plus - minus)/2; curvature = |plus + minus| / |plus - minus| on raw texel channels
            c=diff(dp,dm); cv=diff(dpv,dmv); q=(c[0],c[1]*0.5); qv=(cv[0],cv[1]*0.5)
            sm=diff(dp,(dm[0],-dm[1])); a=np.abs(sm[1]).sum(); b=np.abs(c[1]).sum()
            CURV[(n,k)]=(a/max(b,1e-9),b,a)
            addcol(q,qv,scale=(n,k,None))
        else: addcol(dp,dpv,scale=(n,k,None))
K=len(labels); print('params',K)
def gmat(cl,N):
    r=[];c=[];v=[]
    for k,e in enumerate(cl):
        if e is None: continue
        r.append(e[0]); c.append(np.full(len(e[0]),k)); v.append(e[1])
    return sp.csr_matrix((np.concatenate(v),(np.concatenate(r),np.concatenate(c))),shape=(N,K))
A_tri=[];A_tex=[];A_v=[]; ok=C.vm>=0
RB=Bl.raw(); clipm=np.concatenate([(RB[m]+2.55<254.5).reshape(-1,3) for m in range(16)])  # clip's derivative at the base: 0 where saturated
print('saturated texel-channels',(~clipm).sum(0))
for c in range(3):
    G=gmat(cols[c],NT).tolil() if False else gmat(cols[c],NT)
    # bounce coupling: column k gets bounce_c x G[sh,k]/Rsh_c
    SHROW.append(np.asarray(G[shg].todense()).ravel()); NXROW.append(np.asarray(G[NXG].todense()))
    row=np.asarray(G[shg].todense()).ravel()/Rsh[c]
    bk=np.flatnonzero(np.abs(row)>1e-9)
    if len(bk):
        Bv=sp.csr_matrix((bounce[1][:,c],(bounce[0],np.zeros(len(bounce[0]),int))),shape=(NT,1))
        G=G+Bv@sp.csr_matrix((row[bk],(np.zeros(len(bk),int),bk)),shape=(1,K))
    G=sp.diags(clipm[:,c].astype(float))@G
    A_tri.append((Mtri@G).tocsr()); A_tex.append((Mtex@G).tocsr())
    Gv=gmat(vcols[c],nv).tocsr(); A_v.append(Gv[C.vm[ok]])
print('A built %.0fs'%(time.time()-t0), [a.nnz for a in A_tri],[a.nnz for a in A_tex])
r_tri=(C.allr-C.pas).reshape(-1,4,3); r_tex=C.tRET-C.tours; r_v=C.va[ok]-C.vb[ok]
# saturated rows (pasm and retail both >= 250): no information
w_tri=np.ones_like(r_tri); w_tri[(C.pas.reshape(-1,4,3)>=250)&(C.allr.reshape(-1,4,3)>=250)]=0
pickle.dump(dict(A_tri=A_tri,A_tex=A_tex,A_v=A_v,r_tri=r_tri,r_tex=r_tex,r_v=r_v,w_tri=w_tri,vb=C.vb[ok],labels=labels,fit=fit,info=info,shg=shg,Rsh=Rsh,SHROW=SHROW,NXROW=NXROW,Rnx=np.array([t[3] for t in SHL[1:]]),CURV=CURV),open(OUT,'wb'),protocol=4)
print('saved %.0fs'%(time.time()-t0))
