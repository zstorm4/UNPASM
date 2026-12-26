# tshow.py vol mat state.pkl: our chart sequence for the material vs retail
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
V=int(sys.argv[1]); M=sys.argv[2]
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
loc=Local(b,nb,[(V,M)]); R=loc.R[V]
st=dict(b.state); st.update(pickle.load(open(sys.argv[3],'rb')))
ch=loc.charts(st)[V]
f=lambda c:'+'.join(sorted('%d%s'%(t,'b' if s=='b' else '') for (m,t,s) in c))
for k in range(max(len(ch),len(R))):
    a=f(ch[k]) if k<len(ch) else '-'; r=f(R[k]) if k<len(R) else '-'
    print(k,a,r,'' if a==r else '<<')
