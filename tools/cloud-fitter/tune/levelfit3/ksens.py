# ksens.py <pertt.ld> <pert.ld> <pertm.ld> <delta> <out>: per lamp axis, the response to a +-delta move (per unit) against the +-step one (per unit),
# measured as the L1 change of raw texel light; ratio >> 1 means the light is grazing a surface (non-linear) -> that axis is frozen
import sys,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
Tt=LD(sys.argv[1]); P=LD(sys.argv[2]); M=LD(sys.argv[3]); dl=float(sys.argv[4])
def vecs(L,path):
    nm=names(path); E=L.E; J_=E[:,3].astype(int); o=np.argsort(J_,kind='stable'); Js=J_[o]
    key=(E[:,0].astype(np.int64)*2048+E[:,1].astype(np.int64))*2048+E[:,2].astype(np.int64)
    def get(n):
        j=nm.index(n); a=np.searchsorted(Js,j); b=np.searchsorted(Js,j,side='right'); ii=o[a:b]; return dict(zip(key[ii],E[ii,4:7]))
    return get
gt=vecs(Tt,sys.argv[1]); gp=vecs(P,sys.argv[2]); gm=vecs(M,sys.argv[3])
def l1(a,b):
    ks=set(a)|set(b); return sum(np.abs(a.get(k,0)-b.get(k,0)).sum() for k in ks)
info={}
for l in open('/home/user/src/data/Worlds/we02multi02.txt').read().split('\n')[1:]:
    if l.strip() and not l.startswith('#'):
        f=l.split(' ');
        if f[1] in ('0','1'): info[f[0]]=min(1.5,max(0.1,0.03*float(f[8])))
nmt=names(sys.argv[1]); lamps=sorted({n.split('~')[0] for n in nmt if '~' in n})
out=[]
for n in lamps:
    for a,A,P_,M_ in (('a','A','x','X'),('b','B','y','Y'),('c','C','z','Z')):
        ta,tA,pp,mm=gt(n+'~'+a),gt(n+'~'+A),gp(n+'~'+P_.lower()),gm(n+'~'+M_)
        ks=set(ta)|set(tA)|set(pp)|set(mm); st=info[n]
        z3=np.zeros(3); su=np.array([(ta.get(k,z3)-tA.get(k,z3))/(2*dl) for k in ks]); bu=np.array([(pp.get(k,z3)-mm.get(k,z3))/(2*st) for k in ks])
        big=np.abs(bu).sum(); small=np.abs(su).sum(); nl=np.abs(su-bu).sum()/max(big,1e-9)
        out.append((nl,n,P_.lower(),small,big))
out.sort(reverse=True); open(sys.argv[5],'w').write('\n'.join('%s %s %.3f %.0f %.0f'%(o[1],o[2],o[0],o[3],o[4]) for o in out)+'\n')
for o in out[:40]: print('%-10s %s NL %.2f small %.0f big %.0f'%(o[1],o[2],o[0],o[3],o[4]))
r=np.array([o[0] for o in out]); print('ratio percentiles',np.percentile(r,[10,50,75,90,95]).round(2),'n>2',(r>2).sum(),'n>3',(r>3).sum())
