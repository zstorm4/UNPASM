# ret1.py vol out.pkl [magic]: every material of vol in retail's chart order (members in our order within a chart)
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); nb=fastnb.install(b)
V=int(sys.argv[1]); RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
st=dict(b.state); new={}
for (v,m),s0 in b.state.items():
    if v!=V: continue
    seq=[t for n,lab,*_ in RC for (mm,t,sd) in lab if mm==m]
    assert sorted(seq)==sorted(s0['F']),m
    s=copy.deepcopy(s0); s['F']=seq; new[(v,m)]=s
st.update(new)
if len(sys.argv)>3:
    a,c=sys.argv[3].split('-'); A=(V,a.split(':')[0],int(a.split(':')[1]),False); Cc=(V,c.split(':')[0],int(c.split(':')[1]),False)
    nb.cand[A].discard(Cc); nb.cand[Cc].discard(A); print('magic: removed link',A,Cc)
import fsim
for S in (True,False):
    fsim.STRICT=S; r,d=evaluate(b,b.build(st),(V,)); print('strict',S,r,'first off',d[V][0] if V in d else '-','charts',len(d[V][1]) if V in d else '-')
pickle.dump(new,open(sys.argv[2],'wb'))
T=b.build(st); E=rep.neighbours(T); ch=rep.charts(T,E,V)
for l,w,h in [(1.0,1024,1024),(2.0,512,512),(2.0,1024,512)]:
    p=pack(T,ch,V,l,(w,h)); print(l,w,h,'fits' if p else 'no', max(y+0 for *_,x,y in p) if p else '')
