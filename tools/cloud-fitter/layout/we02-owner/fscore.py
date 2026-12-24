# fscore.py delta.pkl...: score.py's by triangle with pasm r54-b's map 1 changed by the deltas (forecast)
import sys, pickle, math; sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
fn='/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv'
na,nb,T,I,tris=score.read(fn); I=[bytearray(b) for b in I]; k=na+1; w=T[k][0]
for d in sys.argv[1:]:
    for (x,y),dv in pickle.load(open(d,'rb')).items():
        for c in range(3): o=(y*w+x)*3+c; I[k][o]=max(0,min(255,I[k][o]+dv[c]))
S=[0,0,0]; n=0; per={}
for i,(a,b,g,ua,ub) in enumerate(tris):
    s=[0,0,0]
    for wt in score.W:
        p=score.samp(I[a],T[a],sum(wt[j]*ua[2*j] for j in range(3)),sum(wt[j]*ua[2*j+1] for j in range(3)))
        q=score.samp(I[na+b],T[na+b],sum(wt[j]*ub[2*j] for j in range(3)),sum(wt[j]*ub[2*j+1] for j in range(3)))
        for c in range(3): s[c]+=(q[c]-p[c])**2
    for c in range(3): S[c]+=s[c]
    per[i]=sum(s)
N=len(tris); print('by triangle %.4f'%(sum(math.sqrt(S[c]/(4*N)) for c in range(3))/3))
for t in (1768,1769,1740,1739): print(' tri',t,'sq %.0f'%per[t])
