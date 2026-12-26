# mvfb.py init.pkl vm t out : move front t to every F position and its back to every B position; score (others ok, first off, total)
import sys,copy,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb')))
vm=(int(sys.argv[2].split(':')[0]),sys.argv[2].split(':')[1]); t=int(sys.argv[3]); out=sys.argv[4]; V=vm[0]
r0,_=evaluate(b,b.build(st),(3,4))
def sc(s):
    st2=dict(st); st2[vm]=s; r,d=evaluate(b,b.build(st2),(3,4)); return (all(r[v]>=r0[v] for v in (3,4) if v!=V), d[V][0] if d[V][0] is not None else 99999, sum(r.values()))
s0=st[vm]; best=sc(s0); print('start',best,flush=True)
F=[x for x in s0['F'] if x!=t]; Bx=[x for x in s0['B'] if x[0]==t]; B=[x for x in s0['B'] if x[0]!=t]
for p in range(len(F)+1):
    for q in range(len(B)+1):
        s=copy.copy(s0); s['F']=F[:p]+[t]+F[p:]; s['B']=B[:q]+Bx+B[q:]; v=sc(s)
        if v>best:
            best=v; print('best',v,p,q,flush=True); d={k:x for k,x in st.items() if x is not b.state[k]}; d[vm]=s; pickle.dump(d,open(out+'.pkl','wb'))
print('END',best)
