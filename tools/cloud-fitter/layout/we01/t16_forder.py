import sys,pickle,itertools,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open('d_v1.pkl','rb')))
s0=st[(1,'16')]; B0=[t for t,r in s0['B']]; F0=list(s0['F'])
print('F0',F0,'B0',B0)
sub=[int(x) for x in sys.argv[1].split(',')]; bsub=[int(x) for x in sys.argv[2].split(',')]
fpos=sorted(F0.index(t) for t in sub); bpos=sorted(B0.index(t) for t in bsub)
res=[]
for fp in itertools.permutations(sub):
  F=list(F0)
  for p,t in zip(fpos,fp): F[p]=t
  for bp in itertools.permutations(bsub):
    B=list(B0)
    for p,t in zip(bpos,bp): B[p]=t
    for r2 in (0,1,2):
      for r3 in (0,1,2):
        s=copy.deepcopy(s0); s['F']=F; s['B']=[(t,{2:r2,3:r3}.get(t,0)) for t in B]; st[(1,'16')]=s
        r,d=evaluate(b,b.build(st),(1,)); res.append((d[1][0],r[1],fp,bp,r2,r3))
res.sort(reverse=True); print(res[:5])
