# x6h.py vol mat init.pkl group(turned 4) prevfront out.pkl: front order perms x front forms (1/2) x back block perms, rotations 0
import sys,pickle,itertools,copy,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
V=int(sys.argv[1]); M=sys.argv[2]; grp=[int(x) for x in sys.argv[4].split(',')]; prev=int(sys.argv[5])
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
loc=Local(b,nb,[(V,M)]); R=loc.R[V]
s0=pickle.load(open(sys.argv[3],'rb'))[(V,M)]
def score(s):
    S=dict(b.state); S[(V,M)]=s; ch=loc.charts(S)[V]; k=0
    while k<len(ch) and k<len(R) and ch[k]==R[k]: k+=1
    return k,sum(1 for c in ch if c in loc.RS[V])
B0=[t for t,r in s0['B']]; rot=dict(s0['B']); pos=min(B0.index(t) for t in grp)
Bo=[t for t in B0 if t not in grp]
base=[t for t in s0['F'] if t not in grp]
best=None; t0=time.time()
for fp in itertools.permutations(grp):
  F=list(base); i=F.index(prev)+1; F[i:i]=list(fp)
  for fm in itertools.product((1,2),repeat=len(grp)):
    form=dict(s0['form']); form.update(zip(grp,fm))
    for bp in itertools.permutations(grp):
        B=list(Bo); B[pos:pos]=list(bp)
        for rr in ((0,0,0,0),):
            s=dict(F=F,B=[(t,rot[t]) for t in B],exp=True,form=form)
            sc=score(s)
            if best is None or sc>best[0]: best=(sc,s); print(sc,fp,fm,bp,round(time.time()-t0),flush=True)
pickle.dump({(V,M):best[1]},open(sys.argv[6],'wb'))
