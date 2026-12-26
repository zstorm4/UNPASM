# minimf.py vol mat state.pkl out.pkl extra.pkl...: drop forms one at a time (unturned forms 3/4 -> 0; turned form 2 -> 1) while
# the volume's simulator count does not drop
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
V=int(sys.argv[1]); M=sys.argv[2]
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
s=pickle.load(open(sys.argv[3],'rb'))[(V,M)]; ex={}
for p in sys.argv[5:]: ex.update(pickle.load(open(p,'rb')))
def ev(s):
    st=dict(b.state); st.update(ex); st[(V,M)]=s; r,d=evaluate(b,b.build(st),(V,)); return r[V]
best=ev(s); print('start',best,s['form'])
for t,f in sorted(s['form'].items()):
    if f in (1,): continue
    x=copy.deepcopy(s)
    if f==2: x['form'][t]=1
    else: del x['form'][t]
    v=ev(x)
    if v>=best: s=x; best=v; print('drop',t,f,v,flush=True)
print('END',best,s['form']); pickle.dump({(V,M):s},open(sys.argv[4],'wb'))
