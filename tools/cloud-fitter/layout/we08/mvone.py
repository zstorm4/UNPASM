# mvone.py init.pkl vol:mat t lo hi out : move front t to each F position in [lo,hi) (positions in the init order), full fsim score
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); fastnb.install(b)
st=dict(b.state)
if sys.argv[1]!='-': st.update(pickle.load(open(sys.argv[1],'rb')))
vm=(int(sys.argv[2].split(':')[0]),sys.argv[2].split(':')[1]); t=int(sys.argv[3]); lo,hi=int(sys.argv[4]),int(sys.argv[5]); out=sys.argv[6]
V=vm[0]; best=None
for p in range(lo,hi):
    s=copy.deepcopy(st[vm]); s['F'].remove(t); s['F'].insert(p,t); st2=dict(st); st2[vm]=s
    r,d=evaluate(b,b.build(st2),(V,)); v=(r[V], -(d[V][0] if d[V][0] is not None else 9999))
    if best is None or v>best[0]: best=(v,p,s); print(p,v,flush=True)
d={k:x for k,x in st.items() if x is not b.state[k]}; d[vm]=best[2]; pickle.dump(d,open(out,'wb')); print('best',best[:2])
