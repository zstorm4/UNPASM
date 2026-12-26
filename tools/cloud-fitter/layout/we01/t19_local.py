import sys,pickle,itertools,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open('d_v19.pkl','rb')))
V=19; M='19'; s0=st[(V,M)]; B0=[t for t,r in s0['B']]; F0=list(s0['F']); R0={t:r for t,r in s0['B']}
print('F0',F0,'B0',B0)
fsub=[int(x) for x in sys.argv[1].split(',')] if sys.argv[1]!='-' else []; bsub=[int(x) for x in sys.argv[2].split(',')]; rsub=[int(x) for x in sys.argv[3].split(',')]
fpos=sorted(F0.index(t) for t in fsub); bpos=sorted(B0.index(t) for t in bsub)
res=[]
for fp in itertools.permutations(fsub):
  F=list(F0)
  for p,t in zip(fpos,fp): F[p]=t
  for bp in itertools.permutations(bsub):
    B=list(B0)
    for p,t in zip(bpos,bp): B[p]=t
    for rr in itertools.product((0,1,2),repeat=len(rsub)):
        rd=dict(R0); rd.update(dict(zip(rsub,rr)))
        s=copy.deepcopy(s0); s['F']=F; s['B']=[(t,rd[t]) for t in B]; st[(V,M)]=s
        r,d=evaluate(b,b.build(st),(V,)); res.append((d[V][0] if d[V][0] is not None else 999,r[V],fp,bp,rr))
res.sort(reverse=True); print(res[:3])
