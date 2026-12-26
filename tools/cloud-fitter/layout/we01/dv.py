# dv.py vol [state.pkl..]: our chart sequence for a volume: placement, ok flag, member ids, retail chart match
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); fastnb.install(b)
v=int(sys.argv[1]); st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
T=b.build(st); E=rep.neighbours(T); ch=rep.charts(T,E,v); pk=pack(T,ch,v)
fl={}; r,d=evaluate(b,T,(v,),flags=fl)
lo=int(sys.argv[0+0] and 0)
for n,(C,Mn,au,av,x,y) in enumerate(pk):
    ok=[fl[(T[i]['vol'],T[i]['mat'])+T[i]['id']] for i in C]
    print(n,'at',x,y,'ok %d/%d'%(sum(ok),len(ok)),[(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else 'f') for i in C][:8])
