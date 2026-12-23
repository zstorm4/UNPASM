import sys,copy,time; sys.path.insert(0,'tools')
from vsearch import *
base=b.state[(1,'1')]; F0=list(base['F']); print(F0[:5],len(F0))
t0=time.time(); print('base',score(b.state),time.time()-t0,flush=True)
best=(3,0); res=[]
for t in [int(x) for x in sys.argv[1].split(',')]:
    for p in range(len(F0)):
        for f in (0,3):
            F=[x for x in F0 if x!=t]; F.insert(p,t)
            s=copy.deepcopy(base); s['F']=F; s['form']={t:f} if f else {}
            st=dict(b.state); st[(1,'1')]=s; sc=score(st)
            if sc[0]>3: print(t,p,f,sc,flush=True)
            if sc>best: best=sc; print('best',t,p,f,sc,flush=True)
print('done',time.time()-t0)
