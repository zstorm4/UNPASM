# retord.py vol out.pkl keep.pkl...: every one-sided material of vol (not in keep pickles, not two-sided) in retail's chart
# order (members kept in our order within a chart); prints the fsim result with the keep states.
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); fastnb.install(b)
V=int(sys.argv[1]); RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
st=dict(b.state); keep={}
for p in sys.argv[3:]: keep.update(pickle.load(open(p,'rb')))
st.update(keep); new={}
for (v,m),s0 in b.state.items():
    if v!=V or (v,m) in keep or s0['B']: continue
    pos={t:p for p,t in enumerate(s0['F'])}
    seq=[t for n,lab,*_ in RC for (mm,t,sd) in sorted(lab,key=lambda x:pos.get(x[1],0) if x[0]==m else 0) if mm==m]
    if seq!=s0['F']:
        s=copy.deepcopy(s0); s['F']=seq; new[(v,m)]=s
st.update(new); r,d=evaluate(b,b.build(st),(V,)); print(r,'first off',d[V][0],'changed',sorted(new))
pickle.dump(new,open(sys.argv[2],'wb'))
