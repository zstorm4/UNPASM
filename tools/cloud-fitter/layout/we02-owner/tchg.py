import sys,pickle,numpy as np,math; sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
D=pickle.load(open(sys.argv[1],'rb')); base=pickle.load(open('/home/user/work/we02/swarm/map1P/s/base_sq.pkl','rb'))
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv'); I=list(I)
for m,d in D.items():
    o=np.frombuffer(I[na+m],np.uint8).reshape(T[na+m][1],T[na+m][0],3).astype(float); I[na+m]=np.clip(o+d,0,255).astype(np.uint8).tobytes()
ch=[]
for i,(a,b,g,ua,ub) in enumerate(tris):
    if b not in D: continue
    s=np.zeros(3)
    for w in score.W:
        p=score.samp(I[a],T[a],sum(w[k]*ua[2*k] for k in range(3)),sum(w[k]*ua[2*k+1] for k in range(3)))
        q=score.samp(I[na+b],T[na+b],sum(w[k]*ub[2*k] for k in range(3)),sum(w[k]*ub[2*k+1] for k in range(3)))
        s+=(np.array(q)-np.array(p))**2
    d=s.sum()-base[i].sum()
    if abs(d)>1: ch.append((d,i,math.sqrt(base[i].sum()/12),math.sqrt(s.sum()/12)))
ch.sort()
print('%d triangles change; better %d, worse %d'%(len(ch),sum(1 for c in ch if c[0]<0),sum(1 for c in ch if c[0]>0)))
for d,i,a,b in ch[:12]+ch[-6:]: print('  tri %d rms %.1f -> %.1f'%(i,a,b))
