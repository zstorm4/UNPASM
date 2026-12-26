# lex.py group init.pkl vm tris out [rot] [form]: exhaustive over F-slot perms x B-slot perms (x rotations x forms) of tris in vm
import sys,copy,time,pickle,itertools; sys.path.insert(0,'tools')
from local import *; import warnings; warnings.filterwarnings('ignore')
grp=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b); Lc=Local(b,nb,grp)
st=dict(b.state)
if sys.argv[2]!='-': st.update({k:v for k,v in pickle.load(open(sys.argv[2],'rb')).items() if k in grp})
vm=(int(sys.argv[3].split(':')[0]),sys.argv[3].split(':')[1]); R=[int(x) for x in sys.argv[4].split(',')]; out=sys.argv[5]
ROT=len(sys.argv)>6 and sys.argv[6]=='1'; FORM=len(sys.argv)>7 and sys.argv[7]=='1'
s0=st[vm]; F0=s0['F']; B0=s0['B']
fs=sorted(F0.index(t) for t in R); bs=sorted([i for i,x in enumerate(B0) if x[0] in R])
(t0,p0),d0=Lc.score(st); best=((t0,p0),None); print('start',best[0],d0,flush=True); T=time.time(); n=0
for fp in itertools.permutations(R):
    F=list(F0)
    for i,t in zip(fs,fp): F[i]=t
    for bp in itertools.permutations(R):
        for rot in (itertools.product(range(3),repeat=len(R)) if ROT else [None]):
            for fm in (itertools.product(range(3),repeat=len(R)) if FORM else [None]):
                B=list(B0)
                for k,(i,t) in enumerate(zip(bs,bp)): B[i]=(t,rot[k] if rot else dict(B0)[t])
                s=copy.copy(s0); s['F']=F; s['B']=B
                if fm: s['form']=dict(s0.get('form',{})); [s['form'].__setitem__(t,c) if c else s['form'].pop(t,None) for t,c in zip(R,fm)]
                st2=dict(st); st2[vm]=s; sc,d=Lc.score(st2); n+=1
                if sc>best[0]:
                    best=(sc,s); print('best',sc,d,fp,bp,rot,fm,round(time.time()-T),flush=True)
                    pickle.dump({vm:s},open(out+'.pkl','wb'))
print('END',best[0],n,round(time.time()-T))
