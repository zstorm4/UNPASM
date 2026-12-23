# rc1.py out.pkl: vol 1 one-sided materials before material 16 in the flood-checked retail order (rchart_v1c.pkl, seed first),
# material 1 from vs3m.pkl, materials after 16 from ro_v1.pkl
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
RC=pickle.load(open('rchart_v1c.pkl','rb'))[:482]
ro=pickle.load(open('ro_v1.pkl','rb')); keep=pickle.load(open('vs3m.pkl','rb'))
new=dict(keep)
for (v,m),s0 in b.state.items():
    if v!=1 or (v,m) in keep or s0['B']: continue
    if int(m)>16:
        if (v,m) in ro: new[(v,m)]=ro[(v,m)]
        continue
    seq=[t for n,lab,*_ in RC for (mm,t,sd) in lab if mm==m]
    assert sorted(seq)==sorted(s0['F']),m
    if seq!=s0['F']: s=copy.deepcopy(s0); s['F']=seq; new[(v,m)]=s
st=dict(b.state); st.update(new); r,d=evaluate(b,b.build(st),(1,)); print(r,'first off',d[1][0])
pickle.dump(new,open(sys.argv[1],'wb'))
