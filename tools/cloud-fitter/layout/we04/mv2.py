# mv2.py init.pkl vm "t1,t2" out : move the block of backs t1,t2.. to every B position; score (vol3 ok, first off vol4, total)
import sys,copy,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb')))
vm=(int(sys.argv[2].split(':')[0]),sys.argv[2].split(':')[1]); R=[int(x) for x in sys.argv[3].split(',')]; out=sys.argv[4]
def sc(s):
    st2=dict(st); st2[vm]=s; r,d=evaluate(b,b.build(st2),(3,4)); return (r[3]==2670, d[4][0] if d[4][0] is not None else 99999, sum(r.values()))
s0=st[vm]; best=sc(s0); print('start',best,flush=True)
blk=[x for x in s0['B'] if x[0] in R]; rest=[x for x in s0['B'] if x[0] not in R]
for p in range(len(rest)+1):
    s=copy.copy(s0); s['B']=rest[:p]+blk+rest[p:]; v=sc(s)
    if v>best:
        best=v; print('best',v,p,flush=True); d={k:x for k,x in st.items() if x is not b.state[k]}; d[vm]=s; pickle.dump(d,open(out+'.pkl','wb'))
    if p>120: break
print('END',best)
