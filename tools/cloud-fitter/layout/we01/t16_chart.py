import sys,pickle,itertools,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open('d_v1.pkl','rb')))
s0=st[(1,'16')]; B0=[t for t,r in s0['B']]; F0=list(s0['F'])
sub=[int(x) for x in sys.argv[1].split(',')]; bsub=[int(x) for x in sys.argv[2].split(',')]
fpos=sorted(F0.index(t) for t in sub); bpos=sorted(B0.index(t) for t in bsub)
best=None
for fp in itertools.permutations(sub):
  F=list(F0)
  for p,t in zip(fpos,fp): F[p]=t
  for bp in itertools.permutations(bsub):
    B=list(B0)
    for p,t in zip(bpos,bp): B[p]=t
    s=copy.deepcopy(s0); s['F']=F; s['B']=[(t,0) for t in B]; st[(1,'16')]=s
    T=b.build(st); E=rep.neighbours(T); ch=rep.charts(T,E,1)
    ok=False
    for C in ch:
        ids=set((T[i]['mat'],T[i]['id'][0],T[i]['id'][1]) for i in C)
        if ('16',2,False) in ids: ok= ids=={('16',2,False),('16',3,False)}; break
    if ok:
        r,d=evaluate(b,T,(1,)); v=(d[1][0],r[1],fp,bp)
        if best is None or v>best: best=v; print(best,flush=True)
print('done',best)
