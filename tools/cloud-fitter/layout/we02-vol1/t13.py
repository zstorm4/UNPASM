import sys,pickle,copy; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state)
for p in ['runs/fix47.pkl','runs/c1a.pkl']: st.update(pickle.load(open(p,'rb')))
s0=st[(1,'13')]; print(s0)
def ev(s,l):
    st2=dict(st); st2[(1,'13')]=s; r,d,T=e.evaluate(st2,[1],strict=False); print(l,r,d[1][0]); return st2
s=copy.deepcopy(s0); s['form']={0:1,1:1,6:1,7:1}; s['B']=[(t,0) for t in s['F']]; ev(s,'turn default backs')
s2=copy.deepcopy(s); s2['B']=[(t,0) for t in [0,1,6,7,2,3,4,5]]; s2['exp']=True; x=ev(s2,'turn backs 01672345')
pickle.dump({(1,'13'):s2},open('runs/t13.pkl','wb'))
