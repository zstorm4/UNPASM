# ret1.py vol out.pkl [magic]: every material of vol in retail's chart order (members in our order within a chart)
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); nb=fastnb.install(b)
V=int(sys.argv[1]); RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
st=dict(b.state); new={}
for (v,m),s0 in b.state.items():
    if v!=V: continue
    seq=[t for n,lab,*_ in RC for (mm,t,sd) in lab if mm==m and sd=='f']
    assert sorted(seq)==sorted(s0['F']),m
    s=copy.deepcopy(s0); s['F']=seq
    if s0['B'] and not s0['exp']: s['B']=[(t,0) for t in seq]
    if s['F']!=s0['F'] or s['B']!=s0['B']: new[(v,m)]=s
st.update(new)
if len(sys.argv)>3:
    a,c=sys.argv[3].split('-'); A=(V,a.split(':')[0],int(a.split(':')[1]),False); Cc=(V,c.split(':')[0],int(c.split(':')[1]),False)
    nb.cand[A].discard(Cc); nb.cand[Cc].discard(A); print('magic: removed link',A,Cc)
import fsim
for S in (True,False):
    fsim.STRICT=S; r,d=evaluate(b,b.build(st),(V,)); print('strict',S,r,'first off',d[V][0] if V in d else '-','charts',len(d[V][1]) if V in d else '-')
pickle.dump(new,open(sys.argv[2],'wb'))
T=b.build(st); E=rep.neighbours(T); ch=rep.charts(T,E,V)
for l,w,h in []:
    p=pack(T,ch,V,l,(w,h)); print(l,w,h,'fits' if p else 'no', max(y+0 for *_,x,y in p) if p else '')
