# fc.py: forecast order moves with the all-owners scan. A move (a, b) puts visit-triangle b just before a in source order
# (rank(a) - 0.5 + k*1e-6); every shared texel's owner is then the toucher of least rank; raw = that toucher's scan value.
# Forecast = pasm r56-d .lmv + post(new raw) - post(base raw) on the maps that change; by triangle (score.py's 4 points), the
# all-texels proxy (lampN texpts.npz) and per-triangle rms changes.
import sys,math,pickle,collections,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD,load_lmv,taps
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
import os
D='/home/user/work/we02/swarm/ownQ/ld/'
R=os.environ.get('FC_R','')
SC=pickle.load(open(D+'scan%s.pkl'%R,'rb')); VR=SC['VR']
SH=pickle.load(open(D+'shared%s.pkl'%R,'rb'))
BYTRI=collections.defaultdict(list)
for xy,L in SH.items():
    for x in L: BYTRI[x[0]].append(xy)
A,B,T=load_lmv('/home/user/pasm/bakes/we02multi02/r56-d/we02multi02.lmv')
L0=LD(D+{'':'r56new.ld','2':'c2.ld'}[R]); RB=L0.raw(); HAS=L0.HAS
def post(raw,has):
    r=np.clip(np.round(raw+2.55),0,255).astype(np.int64); r[~has]=0; r[has&(r.sum(2)==0)]=[1,0,0]
    return np.maximum(blur(grow(r)),16).astype(float)
PB={}
def postbase(m):
    if m not in PB: PB[m]=post(RB[m],HAS[m])
    return PB[m]
if R=='2':
    LB=LD(D+'r56new.ld'); RB0=LB.raw(); B=list(B)
    for m in RB:
        d=post(RB[m],HAS[m])-post(RB0[m],LB.HAS[m])
        if np.abs(d).max()>0: B[m]=np.clip(B[m]+d,0,255)
TAPS=[(b,taps(B[b].shape[:2],ub),taps(A[a].shape[:2],ua)) for (a,b,g,ua,ub) in T]
def tv(img,tp): return np.array([sum(w*img[y,x] for y,x,w in t) for t in tp])
RT=[tv(A[a],ta) for (a,b,g,ua,ub),(bb,tb,ta) in zip(T,TAPS)]
import os
if os.path.exists(D+'base_sq%s.npy'%R): BSQ=np.load(D+'base_sq%s.npy'%R)
else:
    BSQ=np.array([((tv(B[b],tb)-RT[i])**2).sum(0) for i,(b,tb,ta) in enumerate(TAPS)]); np.save(D+'base_sq%s.npy'%R,BSQ)
TRIMAP=collections.defaultdict(list)
for i,(b,tb,ta) in enumerate(TAPS): TRIMAP[b].append(i)
Z=np.load('/home/user/work/we02/swarm/lampN/texpts.npz'); MB=Z['MB']; IDX=Z['IDX']; W=Z['W']; RET=Z['RET']
def proxy(O):
    ours=np.zeros_like(RET,dtype=float)
    for m in range(len(O)):
        k=MB==m; ours[k]=(O[m].reshape(-1,3)[IDX[k]]*W[k][:,:,None]).sum(1)
    return np.sqrt(((ours-RET)**2).mean(0)).mean()
def owners_after(moves):
    R=dict(VR); touched=set()
    for k,(a,b) in enumerate(moves):
        R[b]=R[a]-0.5+k*1e-6
        touched|=set(BYTRI[b])
    ch={}
    for xy in touched:
        L=SH[xy]; cur=[x for x in L if x[1]][0]; new=min(L,key=lambda x:R[x[0]])
        if new[0]!=cur[0]: ch[xy]=(cur,new)
    return ch
def forecast(moves,verbose=True):
    ch=owners_after(moves)
    RN={}
    for (m,u,v),(cur,new) in ch.items():
        if m not in RN: RN[m]=RB[m].copy()
        RN[m][v,u]=new[2]
    O=list(B); Dm={}
    for m in RN:
        Dm[m]=post(RN[m],HAS[m])-postbase(m); O[m]=np.clip(B[m]+Dm[m],0,255)
    sq=BSQ.copy(); per={}
    for m in RN:
        for i in TRIMAP[m]:
            b,tb,ta=TAPS[i]; s=((tv(O[b],tb)-RT[i])**2).sum(0)
            if np.abs(s-BSQ[i]).sum()>1e-6: per[i]=(math.sqrt(BSQ[i].sum()/12),math.sqrt(s.sum()/12))
            sq[i]=s
    n=len(T); bt=np.sqrt(sq.sum(0)/(4*n)).mean()
    return dict(bytri=bt,proxy=proxy(O),per=per,changed=len(ch),maps=sorted(RN),O=O)
if __name__=='__main__':
    print('base by triangle %.4f proxy %.4f'%(np.sqrt(BSQ.sum(0)/(4*len(T))).mean(),proxy(B)))
