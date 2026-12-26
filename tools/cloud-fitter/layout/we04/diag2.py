# diag2.py vol a [state.pkl] [magic a-b] : non-strict chart listing vs retail
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,fsim
fsim.STRICT=False
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
st=dict(b.state)
if len(sys.argv)>3 and sys.argv[3]!='-': st.update(pickle.load(open(sys.argv[3],'rb')))
V=int(sys.argv[1]); a=int(sys.argv[2])
for mg in sys.argv[4:]:
    x,y=mg.split('-'); A=(V,x.split(':')[0],int(x.split(':')[1]),False); C=(V,y.split(':')[0],int(y.split(':')[1]),False)
    nb.cand[A].discard(C); nb.cand[C].discard(A)
fl={}; T=b.build(st); r,d=evaluate(b,T,(V,),flags=fl); first,ch,per=d[V]
print(r,'first off',first,'charts',len(ch))
pk=pack(T,ch,V)
RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
for n in range(max(0,a-2),min(len(ch),a+10)):
    C,Mn,au,av,x,y=pk[n]
    print(n,per[n],(x,y),[('%s:%d'%(T[i]['mat'],T[i]['id'][0])) for i in ch[n]][:14],'| R',['%s:%d'%(m,t) for m,t,s in RC[n][1][:10]] if n<len(RC) else '',RC[n][2:4] if n<len(RC) else '')
