# lampfc.py <tag> [name=new.ld ...] [own]: forecast pasm r54-b + post(cand raw) - post(base raw); cand raw = base raw with the named lamps'
# direct light replaced by a one-lamp run's, and with 'own' the 1768-before-1769 texels (s/fc1 model). Prints by triangle, texels, vertex change.
import sys,pickle,numpy as np,math
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD,SIZES
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
S='/home/user/work/we02/swarm/map1P/s/'
def post(raw,has):
    r=np.clip(np.round(raw+2.55),0,255).astype(np.int64); r[~has]=0; r[has&(r.sum(2)==0)]=[1,0,0]
    return np.maximum(blur(grow(r)),16).astype(float)
B=LD(S+'base.ld'); RB=B.raw(); RN={m:RB[m].copy() for m in RB}; changed=set(); vd=np.zeros((int(B.VE[:,0].max())+1 if len(B.VE) else 0,3))
for a in sys.argv[2:]:
    if a.startswith('grp=') or a.startswith('grpv='):
        sys.path.insert(0,S); import shared_lite as SL
        vis=a.startswith('grpv='); a=a.split('=',1)[1]
        old,new=[[int(x) for x in g.split(',')] for g in a.split('>')]
        cv={t:SL.cov_of(t) for t in old}; allxy=set().union(*cv.values())
        for xy in allxy:
            o=[t for t in old if xy in cv[t]]; n=[t for t in new if xy in cv[t]]
            if len(o)<2 or o[0]==n[0] or not B.HAS[1][xy[1],xy[0]]: continue
            vo=SL.val(o[0],*xy); vn=SL.val(n[0],*xy); cur=RN[1][xy[1],xy[0]]
            if vis:
                f=min(1.0,max(0.0,cur.sum()/max(vo.sum(),1e-6))); RN[1][xy[1],xy[0]]=cur-f*vo+vn
            else: RN[1][xy[1],xy[0]]+=vn-vo
        changed.add(1); continue
    if a=='own':
        sys.path.insert(0,S); import shared_lite as SL
        for xy in SL.cov_of(1768)&SL.cov_of(1769):
            if B.HAS[1][xy[1],xy[0]]: RN[1][xy[1],xy[0]]+=SL.val(1768,*xy)-SL.val(1769,*xy)
        changed.add(1); continue
    name,f=a.split('='); j=B.names.index(name); N=LD(f); jn=N.names.index(name)
    e=B.E[B.E[:,3]==j]
    for m in set(e[:,0].astype(int)): np.add.at(RN[m],(e[e[:,0]==m][:,1].astype(int),e[e[:,0]==m][:,2].astype(int)),-e[e[:,0]==m][:,4:7]); changed.add(m)
    e=N.E[N.E[:,3]==jn]
    for m in set(e[:,0].astype(int)): np.add.at(RN[m],(e[e[:,0]==m][:,1].astype(int),e[e[:,0]==m][:,2].astype(int)),e[e[:,0]==m][:,4:7]); changed.add(m)
    for VE,jj,sg in ((B.VE,j,-1),(N.VE,jn,1)):
        if VE.ndim==2 and len(VE): v=VE[VE[:,1]==jj]; np.add.at(vd,v[:,0].astype(int),sg*v[:,2:5])
D={m:post(RN[m],B.HAS[m])-post(RB[m],B.HAS[m]) for m in changed}
pickle.dump(D,open(S+'D_%s.pkl'%sys.argv[1],'wb'))
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv')
A=[np.frombuffer(I[m],np.uint8).reshape(T[m][1],T[m][0],3).astype(float) for m in range(na)]
O=[np.frombuffer(I[na+m],np.uint8).reshape(T[na+m][1],T[na+m][0],3).astype(float) for m in range(nb)]
O2=[np.clip(O[m]+D[m],0,255) if m in D else O[m] for m in range(nb)]
def bil(img,u,v):
    h,w,_=img.shape; X=u*w-.5; Y=v*h-.5; x0=math.floor(X); y0=math.floor(Y); fx=X-x0; fy=Y-y0; r=np.zeros(3)
    for dy in (0,1):
        for dx in (0,1): r+=(fx if dx else 1-fx)*(fy if dy else 1-fy)*img[min(h-1,max(0,y0+dy)),min(w-1,max(0,x0+dx))]
    return r
def bytri(OO,only=None):
    Sq=np.zeros(3); per={}
    for i,(a,b,g,ua,ub) in enumerate(tris):
        if only is not None and b not in only: Sq+=base_sq[i]; continue
        s=np.zeros(3)
        for wt in score.W:
            p=bil(A[a],sum(wt[k]*ua[2*k] for k in range(3)),sum(wt[k]*ua[2*k+1] for k in range(3)))
            q=bil(OO[b],sum(wt[k]*ub[2*k] for k in range(3)),sum(wt[k]*ub[2*k+1] for k in range(3)))
            s+=(q-p)**2
        Sq+=s; per[i]=s
    return np.sqrt(Sq/(4*len(tris))).mean(),per
import os
if os.path.exists(S+'base_sq.pkl'): base_sq=pickle.load(open(S+'base_sq.pkl','rb'))
else:
    _,base_sq=bytri(O); pickle.dump(base_sq,open(S+'base_sq.pkl','wb'))
sc,per=bytri(O2,only=set(D))
print('%s: by triangle %.4f'%(sys.argv[1],sc),' maps changed',sorted(D))
Z=np.load('/home/user/work/we02/swarm/lampN/texpts.npz'); MB=Z['MB']; IDX=Z['IDX']; W=Z['W']; RET=Z['RET']
ours=np.zeros_like(RET,dtype=float)
for m in range(nb):
    k=MB==m; ours[k]=(O2[m].reshape(-1,3)[IDX[k]]*W[k][:,:,None]).sum(1)
print('  all texels proxy %.4f'%np.sqrt(((ours-RET)**2).mean(0)).mean())
print('  vertex samples changed: %d, max |change| %.2f, mean |change| %.3f'%(int((np.abs(vd).max(1)>0.5).sum()),np.abs(vd).max() if len(vd) else 0,np.abs(vd).mean() if len(vd) else 0))
PADS=np.array([(-31.5,-7.6,78.2),(-226.8,-2.4,-17.3)])
for p in PADS:
    mx=0
    for i,s in per.items():
        g=tris[i][2]; c=np.array(g[3:12]).reshape(3,3).mean(0)
        if np.linalg.norm(c-p)<14: mx=max(mx,abs(math.sqrt(s.sum()/12)-math.sqrt(base_sq[i].sum()/12)))
    print('  pad at %s: max change of a triangle within 14 units (rms levels) %.3f'%(tuple(p),mx))
