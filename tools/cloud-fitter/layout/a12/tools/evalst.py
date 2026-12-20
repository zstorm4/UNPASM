import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; from estsim import Est
import fastnb, warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b); es=Est(b)
for p in sys.argv[1:]:
    st=dict(b.state); st.update(pickle.load(open(p,'rb'))); fl={}
    r,d=evaluate(b,b.build(st),(2,3,4),fl); print(p,r,sum(r.values()),'est %.4f'%es.score(fl),'first',{v:d[v][0] for v in d})
