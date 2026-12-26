# my/perm36.py out.pkl formset labs state..: material 36 front order permutations of labs (block at the first's place) with the turn set
import sys,pickle,copy,itertools;sys.path.insert(0,'my')
from ev import *
out=sys.argv[1]; fs=[int(x) for x in sys.argv[2].split(',') if x]; labs=[int(x) for x in sys.argv[3].split(',')]
e,b,st=load(*sys.argv[4:]); M='36'
s0=st[(1,M)]; F0=list(s0['F']); q=min(F0.index(x) for x in labs); rest=[x for x in F0 if x not in labs]
best=None
for p in itertools.permutations(labs):
    F=rest[:q]+list(p)+rest[q:]; s=copy.deepcopy(s0); s['F']=F; s['B']=[(t,0) for t in F]; s['form']={t:1 for t in fs}
    s2=dict(st); s2[(1,M)]=s; r,d,T=e.evaluate(s2,[1],strict=False); v=(d[1][0] or 9999,r[1])
    if best is None or v>best[0]: best=(v,s2); print(v,p,flush=True)
pickle.dump({k:x for k,x in best[1].items() if x is not b.state[k]},open(out,'wb')); print('END',best[0])
