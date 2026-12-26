# cmp.py <bake r54-b|r56-d> <ld> [<ld2>]: sim (post: grow 9, blur, floor 16) vs pasm's own bake, per map (RMS over the sim's
# texels) and by triangle (score.py's 4 points); with ld2, the same for it and the difference. Also the swapped triangles.
import sys,math,numpy as np,pickle,os
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD,load_lmv,taps,SIZES
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
def post(raw,has):
    r=np.clip(np.round(raw+2.55),0,255).astype(np.int64); r[~has]=0; r[has&(r.sum(2)==0)]=[1,0,0]
    return np.maximum(blur(grow(r)),16).astype(float)
bake=sys.argv[1]
A,B,T=load_lmv('/home/user/pasm/bakes/we02multi02/%s/we02multi02.lmv'%bake)
def maps(f):
    L=LD(f); R=L.raw(); return {m:post(R[m],L.HAS[m]) for m in R},L.HAS
TAPS=[(b,taps(B[b].shape[:2],ub),taps(A[a].shape[:2],ua),a) for (a,b,pos,ua,ub) in T]
def tv(img,tp): return np.array([sum(w*img[y,x] for y,x,w in t) for t in tp])
PB=[tv(B[b],tb) for (b,tb,ta,a) in TAPS]; RT=[tv(A[a],ta) for (b,tb,ta,a) in TAPS]
def report(f):
    M,H=maps(f); out={}
    per=[math.sqrt(((tv(M[b],tb)-PB[i])**2).mean()) for i,(b,tb,ta,a) in enumerate(TAPS)]
    sq=np.array([((tv(M[b],tb)-PB[i])**2).mean(0) for i,(b,tb,ta,a) in enumerate(TAPS)])
    bytri=np.sqrt(sq.mean(0)).mean()
    pm={}
    for m in M:
        h=H[m]
        if h.sum()==0: continue
        d=M[m][h]-B[m][h]; pm[m]=np.sqrt((d**2).mean(0)).mean()
    return per,bytri,pm,M
fs=sys.argv[2:]; res=[report(f) for f in fs]
for f,(per,bt,pm,M) in zip(fs,res): print(os.path.basename(f),'sim vs pasm by triangle %.4f'%bt)
print('map  '+'  '.join('%10s'%os.path.basename(f)[:10] for f in fs))
for m in sorted(res[0][2]): print('%3d  '%m+'  '.join('%10.4f'%r[2][m] for r in res))
SW=[1764,1768,1769,2285,2286,2287,2298,2300,2529,2530,3336,3337,3339,3395,3396]
print('tri   pasm-vs-retail  '+'  '.join('sim-vs-pasm(%s)'%os.path.basename(f)[:6] for f in fs))
for i in SW:
    print('%5d  %8.1f        '%(i,math.sqrt(((PB[i]-RT[i])**2).mean()))+'  '.join('%10.1f        '%r[0][i] for r in res))
if len(res)==2:
    d=np.array(res[1][0])-np.array(res[0][0]); o=np.argsort(d)
    print('per-triangle sim-vs-pasm change (2nd - 1st), most improved:',[(int(i),round(d[i],1)) for i in o[:12]])
    print('most worsened:',[(int(i),round(d[i],1)) for i in o[::-1][:12]])
    print('triangles changed by >0.5: %d better, %d worse'%((d<-0.5).sum(),(d>0.5).sum()))
    pickle.dump({'per':[r[0] for r in res]},open(os.path.splitext(fs[1])[0]+'.cmp.pkl','wb'))
