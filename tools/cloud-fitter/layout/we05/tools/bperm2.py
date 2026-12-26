# bperm.py init.pkl vm tris out [vols]: all permutations of the B slots of tris, scored by full fsim at-place count
import sys,copy,time,pickle,itertools; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we05multi05.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb')))
vm=(int(sys.argv[2].split(':')[0]),sys.argv[2].split(':')[1]); R=[int(x) for x in sys.argv[3].split(',')]; out=sys.argv[4]
VOLS=tuple(int(x) for x in (sys.argv[5] if len(sys.argv)>5 else '3').split(','))
s0=st[vm]; B0=s0['B']; bs=sorted(i for i,x in enumerate(B0) if x[0] in R); rot=dict(B0)
def sc(s):
    st2=dict(st); st2[vm]=s; r,d=evaluate(b,b.build(st2),VOLS)
    return (r[3]==2670, d[4][0] if d[4][0] is not None else 99999, sum(r.values()))
best=sc(s0); print('start',best,flush=True); T=time.time()
for bp in itertools.permutations(R):
    B=list(B0)
    for i,t in zip(bs,bp): B[i]=(t,rot[t])
    s=copy.copy(s0); s['B']=B; v=sc(s)
    if v>best:
        best=v; print('best',v,bp,round(time.time()-T),flush=True); d=dict(st); d={k:x for k,x in st.items() if x is not b.state[k]}; d[vm]=s; pickle.dump(d,open(out+'.pkl','wb'))
print('END',best,round(time.time()-T))
