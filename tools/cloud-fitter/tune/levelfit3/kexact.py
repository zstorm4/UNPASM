# kexact.py <base.ld> <out.pkl> <tag>=<cand.ld>[:<cand data file>] ... : exact per-lamp change columns from simulated candidates.
# Direct light is per light, so (cand light - base light) is that lamp's exact simulated change; columns from several candidates
# (one choice per lamp) are then combined by kselect.py. Same rows as jfit (by triangle points, lmmap texel points, vrcolors rows),
# same post operator, same bounce coupling (shot scales with the shooter texel's change) and saturation mask.
import sys,os,pickle,time,numpy as np,scipy.sparse as sp
sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
t0=time.time(); BASE=sys.argv[1]; OUT=sys.argv[2]
C=Ctx(); B0=LD('/home/user/work/we02/swarm/lampN/runs/base.ld'); Bl=LD(BASE); bn=names(BASE); jb=len(bn)-1
if os.path.abspath(BASE)!='/home/user/work/we02/swarm/lampN/runs/base.ld':  # current state = pasm r52-c + its predicted change
    R0=measures(C,B0,Bl,verbose=True); C.pas=R0['new']; C.tours=R0['tnew']; C.vb=R0['vnew']
off=np.cumsum([0]+[h*w for h,w in SIZES]); NT=off[-1]
blocks=[]
for m,(h,w) in enumerate(SIZES):
    has=Bl.HAS[m]; ids=np.zeros((h,w,3),np.int64); ids[has,0]=np.arange(1,has.sum()+1); ids[has,1]=1
    G=grow(ids)[:,:,0]; nz=G>0; hidx=np.flatnonzero(has.reshape(-1))
    src=np.full(h*w,-1); src[nz.reshape(-1)]=hidx[G[nz]-1]
    rows=[];cols=[];cnt=np.zeros((h,w)); Y,X=np.mgrid[0:h,0:w]
    for dx in (-1,0,1):
        for dy in (-1,0,1):
            yy=np.clip(Y+dy,0,h-1); xx=np.clip(X+dx,0,w-1); nb=(yy*w+xx); ok=nz&nz.reshape(-1)[nb]
            rows.append((Y*w+X)[ok]); cols.append(src[nb[ok]]); cnt+=nz.reshape(-1)[nb]
    rows=np.concatenate(rows); cols=np.concatenate(cols); val=1.0/cnt.reshape(-1)[rows]
    blocks.append(sp.csr_matrix((val,(rows,cols)),shape=(h*w,h*w)))
P=sp.block_diag(blocks,format='csr')
r_=[];c_=[];v_=[]
for i,(b,rb,rv) in enumerate(C.S.pts):
    for q,tp in enumerate(rb):
        for y,x,wt in tp: r_.append(i*4+q); c_.append(off[b]+y*SIZES[b][1]+x); v_.append(wt)
Ttri=sp.csr_matrix((v_,(r_,c_)),shape=(len(C.S.pts)*4,NT))
n=len(C.tMB); Ttex=sp.csr_matrix((C.tW.reshape(-1),(np.repeat(np.arange(n),4),(off[C.tMB][:,None]+C.tIDX).reshape(-1))),shape=(n,NT))
Mtri=(Ttri@P).tocsr(); Mtex=(Ttex@P).tocsr()
def lv(L,j):
    E=L.E; k=E[:,3].astype(int)==j; e=E[k]
    return off[e[:,0].astype(int)]+e[:,1].astype(np.int64)*np.array(SIZES)[e[:,0].astype(int),1]+e[:,2].astype(np.int64), e[:,4:7]
def vv(L,j):
    V=L.VE; k=V[:,1].astype(int)==j; return V[k,0].astype(int),V[k,2:5]
def diff(a,b):
    g=np.concatenate([a[0],b[0]]); v=np.concatenate([a[1],-b[1]]); u,inv=np.unique(g,return_inverse=True); s=np.zeros((len(u),3)); np.add.at(s,inv,v); return (u,s)
bounce=lv(Bl,jb); SHL=shooter(Bl,40); sh=SHL[0]; shg=off[sh[0]]+sh[1]*SIZES[sh[0]][1]+sh[2]; Rsh=sh[3]
NXG=[off[t[0]]+t[1]*SIZES[t[0]][1]+t[2] for t in SHL[1:]]
cols=[];vcols=[];labels=[]
for a in sys.argv[3:]:
    tag,rest=a.split('=',1); cl=rest.split(':')[0]; N=LD(cl); nn=names(cl); assert len(nn)==len(bn)
    for j,(x,y) in enumerate(zip(bn[:-1],nn[:-1])):
        assert x==y
        d=diff(lv(N,j),lv(Bl,j)); dv=diff(vv(N,j),vv(Bl,j))
        if np.abs(d[1]).sum()+np.abs(dv[1]).sum()<1e-6: continue
        cols.append(d); vcols.append(dv); labels.append((x,tag))
K=len(labels); print('columns',K,'%.0fs'%(time.time()-t0))
def gm(cl,N,c):
    r=np.concatenate([e[0] for e in cl]); k=np.concatenate([np.full(len(e[0]),i) for i,e in enumerate(cl)]); v=np.concatenate([e[1][:,c] for e in cl])
    return sp.csr_matrix((v,(r,k)),shape=(N,K))
RB=Bl.raw(); clipm=np.concatenate([(RB[m]+2.55<254.5).reshape(-1,3) for m in range(16)]); ok=C.vm>=0; nv=len(C.vret)
A_tri=[];A_tex=[];A_v=[];SHROW=[];NXROW=[]
for c in range(3):
    G=gm(cols,NT,c); SHROW.append(np.asarray(G[shg].todense()).ravel()); NXROW.append(np.asarray(G[NXG].todense()))
    row=SHROW[-1]/Rsh[c]; bk=np.flatnonzero(np.abs(row)>1e-9)
    if len(bk):
        Bv=sp.csr_matrix((bounce[1][:,c],(bounce[0],np.zeros(len(bounce[0]),int))),shape=(NT,1))
        G=G+Bv@sp.csr_matrix((row[bk],(np.zeros(len(bk),int),bk)),shape=(1,K))
    G=sp.diags(clipm[:,c].astype(float))@G
    A_tri.append((Mtri@G).tocsr()); A_tex.append((Mtex@G).tocsr()); A_v.append(gm(vcols,nv,c).tocsr()[C.vm[ok]])
r_tri=(C.allr-C.pas).reshape(-1,4,3); r_tex=C.tRET-C.tours; r_v=C.va[ok]-C.vb[ok]
w_tri=np.ones_like(r_tri); w_tri[(C.pas.reshape(-1,4,3)>=250)&(C.allr.reshape(-1,4,3)>=250)]=0
pickle.dump(dict(A_tri=A_tri,A_tex=A_tex,A_v=A_v,r_tri=r_tri,r_tex=r_tex,r_v=r_v,w_tri=w_tri,labels=labels,shg=shg,Rsh=Rsh,SHROW=SHROW,NXROW=NXROW,
  Rnx=np.array([t[3] for t in SHL[1:]]),vb=C.vb[ok],srcs={a.split('=',1)[0]:a.split('=',1)[1] for a in sys.argv[3:]}),open(OUT,'wb'),protocol=4)
print('saved %.0fs'%(time.time()-t0))
