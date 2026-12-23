import sys,pickle,itertools,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open('d_v1.pkl','rb')))
s0=st[(1,'16')]; B0=[t for t,r in s0['B']]
def chart_of(T,E,ch,key):
    for C in ch:
        ids=set((T[i]['mat'],T[i]['id'][0],T[i]['id'][1]) for i in C)
        if key in ids: return ids
best=None
sub=[2,3,8,11]; pos=sorted(B0.index(t) for t in sub)
for perm in itertools.permutations(sub):
    B=list(B0)
    for p,t in zip(pos,perm): B[p]=t
    for r2 in (0,1,2):
      for r3 in (0,1,2):
        s=copy.deepcopy(s0); s['B']=[(t,{2:r2,3:r3}.get(t,0)) for t in B]; st[(1,'16')]=s
        T=b.build(st); E=rep.neighbours(T); ch=rep.charts(T,E,1)
        c=chart_of(T,E,ch,('16',2,False))
        if c=={('16',2,False),('16',3,False)}:
            r,d=evaluate(b,T,(1,)); print('OK',perm,r2,r3,r[1],d[1][0]); best=(perm,r2,r3)
print('done',best)
