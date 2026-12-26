import sys,pickle,numpy as np,math,collections; sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
D=pickle.load(open(sys.argv[1],'rb'))
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv')
I=list(I)
for m,d in D.items():
    o=np.frombuffer(I[na+m],np.uint8).reshape(T[na+m][1],T[na+m][0],3).astype(float); I[na+m]=np.clip(o+d,0,255).astype(np.uint8).tobytes()
R=[]
for i,(a,b,g,ua,ub) in enumerate(tris):
    s=[0,0,0]; dm=0
    for w in score.W:
        p=score.samp(I[a],T[a],sum(w[k]*ua[2*k] for k in range(3)),sum(w[k]*ua[2*k+1] for k in range(3)))
        q=score.samp(I[na+b],T[na+b],sum(w[k]*ub[2*k] for k in range(3)),sum(w[k]*ub[2*k+1] for k in range(3)))
        for c in range(3): s[c]+=(q[c]-p[c])**2
        dm+=sum(q[c]-p[c] for c in range(3))/12
    R.append((i,b,s,dm,g))
tot=sum(sum(r[2]) for r in R); N=len(R)
print('by triangle %.4f'%(sum(math.sqrt(sum(r[2][c] for r in R)/(4*N)) for c in range(3))/3))
for m in (1,12,15): print(' map %d share %.1f%%'%(m,100*sum(sum(r[2]) for r in R if r[1]==m)/tot))
for r in sorted(R,key=lambda r:-sum(r[2]))[:15]: print('  %5.2f%% tri %d map %d %+.0f at %s'%(100*sum(r[2])/tot,r[0],r[1],r[3],tuple(round(x,1) for x in r[4][3:6])))
