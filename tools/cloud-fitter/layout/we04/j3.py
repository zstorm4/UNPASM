import sys,pickle,copy,itertools,time
sys.argv=['x','3','21','0','0','og3.pkl']; sys.path.insert(0,'tools'); import osearch as O
s0=O.st0[(3,'21')]; F0=s0['F']
B9=[5,11,18,19]; B12=[25,38,39,31]; best=None; t0=time.time()
for p9 in itertools.permutations(B9):
  for p12 in itertools.permutations(B12):
    for fm in itertools.product((0,3,4),repeat=2):
        F=list(F0); i=F.index(5) if False else min(F.index(t) for t in B9)
        F=[t for t in F if t not in B9]; F[i:i]=list(p9)
        j=min(F.index(t) for t in B12); F=[t for t in F if t not in B12]; F[j:j]=list(p12)
        s=copy.deepcopy(s0); s['F']=F; f=dict(s0['form'])
        for t,x in zip(p12[:2],fm):
            if x: f[t]=x
            else: f.pop(t,None)
        s['form']=f
        st=dict(O.st0); st[(3,'21')]=s; r=O.score(st)
        if best is None or r>best[0]: best=(r,s); print(r,p9,p12,fm,round(time.time()-t0),flush=True)
pickle.dump({(3,'21'):best[1]},open('j3.pkl','wb'))
