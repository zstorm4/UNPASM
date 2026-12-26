import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
st=dict(b.state)
if len(sys.argv)>3: st.update(pickle.load(open(sys.argv[3],'rb')))
V=int(sys.argv[1]); a=int(sys.argv[2])
fl={}; r,d=evaluate(b,b.build(st),(V,),flags=fl); first,ch,per=d[V]; T=b.build(st)
print(r,'first off',first,'charts',len(ch))
_,_,_,pk=None,None,None,pack(T,ch,V)
RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
for n in range(max(0,a-3),min(len(ch),a+12)):
    C,Mn,au,av,x,y=pk[n]
    print(n,per[n],(x,y),[('%s:%d%s'%(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else 'f')) for i in ch[n]][:12],'| R',RC[n][1][:6] if n<len(RC) else '',RC[n][2:4] if n<len(RC) else '')
