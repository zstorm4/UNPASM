# diag1.py vol [n]: our chart sequence vs retail chart sets near the first off chart
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
from rorder import load,retail_groups,placement
V=int(sys.argv[1]); N=int(sys.argv[2]) if len(sys.argv)>2 else 8
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
T=b.build(st); r,d=evaluate(b,T,(V,)); first,ch,per=d[V]
R=load('committed/pkx.csv',V); vt=[i for i,t in enumerate(T) if t['vol']==V]
G=retail_groups(R); gi={}
for k,g in enumerate(G):
    for i in g: gi[vt[i]]=k
lab=lambda i:'%s:%d%s'%(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else '')
print('vol',V,'at',r[V],'first off',first,'charts',len(ch),'retail charts',len(G))
for n in range(max(0,first-2),min(len(ch),first+N)):
    C=ch[n]; rs=set(gi[i] for i in C)
    print(n,per[n],'ours',[lab(i) for i in C],' retail groups',[[lab(vt[i]) for i in sorted(G[k])] for k in rs])
