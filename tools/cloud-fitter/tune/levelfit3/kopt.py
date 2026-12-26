# kopt.py <cur.ld> <cur data file> <out data file> <opt.ld>... [key=val]: exact per-lamp option search with free per-channel strength.
# Every option is an exactly simulated variant of a lamp (the current line, or a copy moved/resized in a pert run: names lamp~x ...).
# Direct light is linear in intensity, so option o at per-channel scale a gives exactly a_c x (o's light); the model is the lampK model
# (pasm r52-c + post(sim change) at score points, lmmap texel points, vrcolors rows; shot scales with the shooter texel; saturated texels
# frozen). Coordinate descent: per lamp, for each option the best scales (closed form per channel, bounded), keep the best option.
import sys,os,pickle,time,numpy as np,scipy.sparse as sp
sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
t0=time.time()
args=[a for a in sys.argv[1:] if '=' not in a]; kv=dict(a.split('=',1) for a in sys.argv[1:] if '=' in a)
CURLD,CURDATA,OUT=args[:3]; OPTS=args[3:]
opt=dict(wtri=1.0,wtex=0.5,wv=0.5,vd=2.0,margin=1.12,smin=0.4,smax=2.0,only='',ban='',eps=1e-6,strengthonly=0,movecost=0.0)
for k,v in kv.items(): opt[k]=type(opt[k])(v)
C=Ctx(); B0=LD(J+'runs/base.ld'); Bl=LD(CURLD); bn=names(CURLD); jb=len(bn)-1
if os.path.abspath(CURLD)!=J+'runs/base.ld':
    R0=measures(C,B0,Bl,verbose=True); C.pas=R0['new']; C.tours=R0['tnew']; C.vb=R0['vnew']
# fittable lamps (lampK rule): fitlist, not within radius+4 of a pad
fl=set(open(J+'fitlist.txt').read().strip().split(','))-{'lmshoot','lmshoot5'}
if opt['only']: fl&=set(opt['only'].split(','))
if opt['ban']: fl-=set(opt['ban'].split(','))
lines={l.split(' ')[0]:l for l in open(CURDATA).read().split('\n')[1:] if l.strip() and not l.startswith('#')}
fit=[]
for n in bn[:-1]:
    if n not in fl: continue
    f=lines[n].split(' '); p=np.array([float(f[2]),float(f[3]),float(f[4])]); r=float(f[8])
    if np.min(np.linalg.norm(PADS-p,axis=1)-r)>4: fit.append(n)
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
n_=len(C.tMB); Ttex=sp.csr_matrix((C.tW.reshape(-1),(np.repeat(np.arange(n_),4),(off[C.tMB][:,None]+C.tIDX).reshape(-1))),shape=(n_,NT))
Mtri=(Ttri@P).tocsr(); Mtex=(Ttex@P).tocsr()
def lvall(L):
    E=L.E; J_=E[:,3].astype(int); o=np.argsort(J_,kind='stable'); Js=J_[o]
    g=off[E[o,0].astype(int)]+E[o,1].astype(np.int64)*np.array(SIZES)[E[o,0].astype(int),1]+E[o,2].astype(np.int64); v=E[o,4:7]
    V=L.VE; JV=V[:,1].astype(int); ov=np.argsort(JV,kind='stable'); JVs=JV[ov]
    def get(j):
        a,b=np.searchsorted(Js,j),np.searchsorted(Js,j,side='right'); c,d=np.searchsorted(JVs,j),np.searchsorted(JVs,j,side='right')
        return (g[a:b],v[a:b]),(V[ov[c:d],0].astype(int),V[ov[c:d],2:5])
    return get
labels=[];cols=[];vcols=[]
gcur=lvall(Bl); bidx={n:i for i,n in enumerate(bn)}
for n in fit:
    a,b=gcur(bidx[n]); labels.append((n,'')); cols.append(a); vcols.append(b)
for p in OPTS:
    L=LD(p); pn=names(p); g=lvall(L)
    for j,nm in enumerate(pn):
        if '~' not in nm: continue
        base,tag=nm.split('~')
        if base not in fit: continue
        a,b=g(j); labels.append((base,tag)); cols.append(a); vcols.append(b)
    del L
K=len(labels); print('options',K,'lamps',len(fit),'%.0fs'%(time.time()-t0)); sys.stdout.flush()
def gm(cl,N,c):
    r=np.concatenate([e[0] for e in cl]); k=np.concatenate([np.full(len(e[0]),i) for i,e in enumerate(cl)]); v=np.concatenate([e[1][:,c] for e in cl])
    return sp.csr_matrix((v,(r,k)),shape=(N,K))
bounce=gcur(jb)[0]; SHL=shooter(Bl,40); sh=SHL[0]; shg=off[sh[0]]+sh[1]*SIZES[sh[0]][1]+sh[2]; Rsh=sh[3]
NXG=[off[t[0]]+t[1]*SIZES[t[0]][1]+t[2] for t in SHL[1:]]; Rnx=np.array([t[3] for t in SHL[1:]])
RB=Bl.raw(); clipm=np.concatenate([(RB[m]+2.55<254.5).reshape(-1,3) for m in range(16)]); ok=C.vm>=0; nv=len(C.vret)
r_tri=(C.allr-C.pas).reshape(-1,4,3); r_tex=C.tRET-C.tours; r_v=C.va[ok]-C.vb[ok]
w_tri=np.ones_like(r_tri); w_tri[(C.pas.reshape(-1,4,3)>=250)&(C.allr.reshape(-1,4,3)>=250)]=0
s_tri=np.sqrt((r_tri**2).reshape(-1,3).mean(0)).mean(); s_tex=np.sqrt((r_tex**2).mean(0)).mean()
a1=opt['wtri']/(r_tri.size*s_tri**2); a2=opt['wtex']/(r_tex.size*s_tex**2)
wv_=1/np.maximum(np.abs(r_v),opt['vd']); wv_[(C.vb[ok]>=254)&(r_v>0)]=0; a3=opt['wv']/(wv_*r_v**2).sum()
H=[];g=[];SH=[];NX=[];AT=[];AX=[];AV=[]
for c in range(3):
    G=gm(cols,NT,c); SH.append(np.asarray(G[shg].todense()).ravel()); NX.append(np.asarray(G[NXG].todense()))
    row=SH[-1]/Rsh[c]; bk=np.flatnonzero(np.abs(row)>1e-9)
    if len(bk):
        Bv=sp.csr_matrix((bounce[1][:,c],(bounce[0],np.zeros(len(bounce[0]),int))),shape=(NT,1))
        G=G+Bv@sp.csr_matrix((row[bk],(np.zeros(len(bk),int),bk)),shape=(1,K))
    G=sp.diags(clipm[:,c].astype(float))@G
    At=(Mtri@G).tocsr(); Ax=(Mtex@G).tocsr(); Av=gm(vcols,nv,c).tocsr()[C.vm[ok]]
    W=sp.diags(w_tri[:,:,c].reshape(-1))
    H.append(a1*(At.T@W@At).toarray()+a2*(Ax.T@Ax).toarray()+a3*(Av.T@sp.diags(wv_[:,c])@Av).toarray())
    g.append(a1*(At.T@(w_tri[:,:,c]*r_tri[:,:,c]).reshape(-1))+a2*(Ax.T@r_tex[:,c])+a3*(Av.T@(wv_[:,c]*r_v[:,c])))
    AT.append(At); AX.append(Ax); AV.append(Av)
print('model built %.0fs'%(time.time()-t0)); sys.stdout.flush()
idx={}
for k,(n,t) in enumerate(labels): idx.setdefault(n,{})[t]=k
X=np.zeros((3,K))  # coefficient per column per channel; lamp change = sum_k X[c,k] col_k
f=lambda X:sum(0.5*X[c]@H[c]@X[c]-g[c]@X[c] for c in range(3))
def shot_ok(X):
    dsh=sum(SH[c]@X[c] for c in range(3)); dnx=sum(NX[c]@X[c] for c in range(3))
    return Rsh.sum()+dsh>=opt['margin']*(Rnx.sum(1)+dnx).max()
choice={n:('',np.ones(3)) for n in fit}
HX=[H[c]@X[c] for c in range(3)]; fprev=0.
for it in range(60):
    nch=0
    for n in fit:
        ks=idx[n]; kk=list(ks.values()); k0=ks['']
        # remove lamp n's part
        q=[g[c][kk]-(HX[c][kk]-H[c][np.ix_(kk,kk)]@X[c][kk]) for c in range(3)]
        Hl=[H[c][np.ix_(kk,kk)] for c in range(3)]; pos={k:i for i,k in enumerate(kk)}; i0=pos[k0]
        cands=[]
        for t,k in ks.items():
            if opt['strengthonly'] and t: continue
            i=pos[k]; val=0; a=np.ones(3); y=[]
            for c in range(3):
                if t=='':
                    hh=Hl[c][i0,i0]; s=q[c][i0]/hh if hh>0 else 0; s=np.clip(s,opt['smin']-1,opt['smax']-1); a[c]=1+s
                    val+=0.5*hh*s*s-q[c][i0]*s
                else:
                    hh=Hl[c][i,i]; s=(q[c][i]+Hl[c][i0,i])/hh if hh>0 else 1; s=np.clip(s,opt['smin'],opt['smax']); a[c]=s
                    val+=0.5*(Hl[c][i0,i0]-2*s*Hl[c][i0,i]+s*s*hh)-(-q[c][i0]+s*q[c][i])
            if t: val+=opt['movecost']
            cands.append((val,t,a))
        cands.sort(key=lambda z:z[0])
        old=choice[n]
        for val,t,a in cands:
            Xn=X.copy(); Xn[:,kk]=0
            if t=='': Xn[:,k0]=a-1
            else: Xn[:,k0]=-1; Xn[:,ks[t]]=a
            if n in ('lmshoot','lmshoot5') or not shot_ok(Xn): continue
            break
        else: continue
        if t!=old[0] or np.abs(a-old[1]).max()>1e-3:
            if t!=old[0]: nch+=1
            for c in range(3): HX[c]+=H[c][:,kk]@(Xn[c][kk]-X[c][kk])
            X=Xn; choice[n]=(t,a)
    print('pass',it,'option changes',nch,'objective %.6f'%f(X)); sys.stdout.flush()
    fx=f(X)
    if nch==0 and fprev-fx<1e-6: break
    fprev=fx
def pred(X):
    e=np.stack([(r_tri[:,:,c].reshape(-1)-AT[c]@X[c]) for c in range(3)],1); t1=np.sqrt((e**2).mean(0)).mean()
    e=np.stack([r_tex[:,c]-AX[c]@X[c] for c in range(3)],1); t2=np.sqrt((e**2).mean(0)).mean()
    e=np.stack([r_v[:,c]-AV[c]@X[c] for c in range(3)],1); t3=np.abs(e).mean(); return t1,t2,t3
print('model: by tri %.4f -> %.4f; texels %.4f -> %.4f; vrcolors(matched) %.4f -> %.4f'%tuple(np.array([pred(np.zeros((3,K))),pred(X)]).T.reshape(-1)))
from collections import Counter
print('options chosen',Counter(t for t,a in choice.values()))
# write the data file: chosen option's position/radius (exact pert string), scaled colour
optlines={}
for p in OPTS:
    for l in open(p+'.lights').read().split('\n')[1:]:
        if '~' in l.split(' ')[0]: optlines[l.split(' ')[0]]=l
def fmt(v,d): s=('%.'+str(d)+'f')%v; s=s.rstrip('0').rstrip('.') if '.' in s else s; return '0' if s in ('-0','') else s
src=open(CURDATA,'rb').read().split(b'\n'); nchg=0; log=[]
for i,Lb in enumerate(src):
    if Lb.startswith(b'#') or not Lb.strip(): continue
    f=Lb.decode('latin1').split(' ')
    if f[0] not in choice: continue
    t,a=choice[f[0]]
    if t=='' and np.abs(a-1).max()<2e-3: continue
    if t:
        o=optlines[f[0]+'~'+t].split(' ')
        for k in (2,3,4,8): f[k]=fmt(float(o[k]),4)
    I=float(f[12]); col=np.array([float(f[9]),float(f[10]),float(f[11])])*I*a; I2=col.max(); col=col/I2
    f[9],f[10],f[11]=[fmt(c,4) for c in col]; f[12]=fmt(I2,5)
    src[i]=' '.join(f).encode('latin1'); nchg+=1; log.append('%s %s %.3f/%.3f/%.3f'%(f[0],t or '-',*a))
open(OUT,'wb').write(b'\n'.join(src)); open(OUT+'.choice','w').write('\n'.join(log)+'\n')
print(nchg,'lamp lines changed; %.0fs'%(time.time()-t0))
