# fbperm.py init.pkl vm tris out [vols]: F-slot perms x B-slot perms of tris, scored by full fsim at-place count over vols
import sys,copy,time,pickle,itertools; sys.path.insert(0,'tools')
from local import *; import warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b); Lc=Local(b,nb,[(3,'14'),(4,'12')])
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb')))
vm=(int(sys.argv[2].split(':')[0]),sys.argv[2].split(':')[1]); R=[int(x) for x in sys.argv[3].split(',')]; out=sys.argv[4]
VOLS=tuple(int(x) for x in (sys.argv[5] if len(sys.argv)>5 else '3,4').split(','))
s0=st[vm]; F0=s0['F']; B0=s0['B']; fs=sorted(F0.index(t) for t in R); bs=sorted(i for i,x in enumerate(B0) if x[0] in R); rot=dict(B0)
def sc(s):
    st2=dict(st); st2[vm]=s; (t,p),d=Lc.score(st2); return (t,p),d
best,r0=sc(s0); print('start',best,r0,flush=True); T=time.time()
for fp in itertools.permutations(R):
    F=list(F0)
    for i,t in zip(fs,fp): F[i]=t
    for bp in itertools.permutations(R):
        B=list(B0)
        for i,t in zip(bs,bp): B[i]=(t,rot[t])
        s=copy.copy(s0); s['F']=F; s['B']=B; v,r=sc(s)
        if v>best:
            best=v; print('best',v,r,fp,bp,round(time.time()-T),flush=True); d={k:x for k,x in st.items() if x is not b.state[k]}; d[vm]=s; pickle.dump(d,open(out+'.pkl','wb'))
print('END',best,round(time.time()-T))
