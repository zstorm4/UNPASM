# minim1.py: drop vs3's sliver changes one at a time (forms, then positions) while vol 1 (with ro_v1) keeps its count
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
ro=pickle.load(open('ro_v1.pkl','rb')); s=pickle.load(open('vs3_1.pkl','rb'))[(1,'1')]
def ev(s):
    st=dict(b.state); st.update(ro); st[(1,'1')]=s; r,d=evaluate(b,b.build(st),(1,)); return r[1]
F0=b.state[(1,'1')]['F']; target=ev(s); print('start',target,s['form'],flush=True)
for t in list(s['form']):
    x=copy.deepcopy(s); del x['form'][t]; v=ev(x)
    if v>=target: s=x; target=v; print('drop form',t,v,flush=True)
S=[26,27,28,29,30,46,87,88,25,31]
for t in S:
    x=copy.deepcopy(s); F=[y for y in x['F'] if y!=t]
    # put t back right after its base predecessor
    p=F0.index(t); pred=[y for y in F0[:p]]
    i=0
    for k,y in enumerate(F):
        if y in pred: i=k+1
    F.insert(i,t); x['F']=F; v=ev(x)
    if v>=target: s=x; target=v; print('restore pos',t,v,flush=True)
print('END',target,s['form'],[ (t,s['F'].index(t),F0.index(t)) for t in S])
pickle.dump({(1,'1'):s},open('vs3m.pkl','wb'))
