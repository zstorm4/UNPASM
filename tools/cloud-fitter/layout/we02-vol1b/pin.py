# pin.py in.pkl out.pkl: fronts the writer can't place (duplicates shared with another lmpack material, untokened) back to their base index
import sys,pickle,copy; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state); new=pickle.load(open(sys.argv[1],'rb')); st.update(new)
key=lambda P:tuple(sorted(tuple(round(x,2) for x in P[3*c:3*c+3]) for c in range(3)))
for (v,m),s in list(new.items()):
    others=set(key(b.front[(v,m2,t)]['P']) for (v2,m2,t) in b.front if v2==v and m2!=m)
    F0=b.state[(v,m)]['F']
    pinned=[(p,t) for p,t in enumerate(F0) if key(b.front[(v,m,t)]['P']) in others]
    nt=pickle.load(open('notok.pkl','rb')).get((v,m),[])
    pinned+= [(p,t) for t,p,_ in nt]
    if not pinned: continue
    pinned=sorted(set(pinned)); F=[t for t in s['F'] if t not in set(t for p,t in pinned)]
    for p,t in pinned: F.insert(p,t)
    s2=copy.deepcopy(s); s2['F']=F
    if s['B'] and not s.get('exp'): s2['B']=[(t,0) for t in F]
    new[(v,m)]=s2; print((v,m),'pinned',len(pinned))
r0=e.evaluate({**b.state,**pickle.load(open(sys.argv[1],'rb'))},sorted(set(v for v,m in new)),strict=False)[0]
r=e.evaluate({**b.state,**new},sorted(set(v for v,m in new)),strict=False)[0]; print('before',r0,'after',r)
pickle.dump(new,open(sys.argv[2],'wb'))
