import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb')))
fl={}; r,d=evaluate(b,b.build(st),(4,),flags=fl); first,ch,per=d[4]; T=b.build(st)
print(r)
for n in range(first-3,first+int(sys.argv[2]) if len(sys.argv)>2 else first+10): print(n,per[n],[('%s:%d%s'%(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else 'f')) for i in ch[n]])
B=st[(4,'12')]['B']; print([x for x in B[:70]])
