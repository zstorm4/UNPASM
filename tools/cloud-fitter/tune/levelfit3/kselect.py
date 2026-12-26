# kselect.py <ex.pkl> <out data file> [wtri= wtex= wv= vd= margin= ban=lamp,lamp]: choose for each lamp one simulated option (or keep its line)
# by coordinate descent on the quadratic model of the exact per-lamp columns; writes the data file (chosen lamps' lines from their
# candidate's data file, every other byte from the current data file) and prints the model's measures.
import sys,pickle,numpy as np,scipy.sparse as sp
Z=pickle.load(open(sys.argv[1],'rb')); OUT=sys.argv[2]
opt=dict(wtri=1.0,wtex=0.5,wv=0.5,vd=2.0,margin=1.12,ban='',must='',cost=0.0,cur='/home/user/src/data/Worlds/we02multi02.txt')
for a in sys.argv[3:]:
    k,v=a.split('='); opt[k]=type(opt[k])(v) if not isinstance(opt[k],str) else v
labels=Z['labels']; K=len(labels); r_tri=Z['r_tri']; r_tex=Z['r_tex']; r_v=Z['r_v']; w_tri=Z['w_tri']
s_tri=np.sqrt((r_tri**2).reshape(-1,3).mean(0)).mean(); s_tex=np.sqrt((r_tex**2).mean(0)).mean()
a1=opt['wtri']/(r_tri.size*s_tri**2); a2=opt['wtex']/(r_tex.size*s_tex**2)
wv_=1/np.maximum(np.abs(r_v),opt['vd']); vb=Z.get('vb',None); vb=vb if vb is not None else np.load('/home/user/work/we02/swarm/lampN/vrmap.npz')['b'][np.load('/home/user/work/we02/swarm/lampN/vrmap.npz')['m']>=0].astype(float); wv_[(vb>=254)&(r_v>0)]=0
a3=opt['wv']/(wv_*r_v**2).sum()
H=np.zeros((K,K)); g=np.zeros(K)
for c in range(3):
    A=Z['A_tri'][c]; W=sp.diags(w_tri[:,:,c].reshape(-1)); H+=a1*(A.T@W@A).toarray(); g+=a1*(A.T@(w_tri[:,:,c]*r_tri[:,:,c]).reshape(-1))
    A=Z['A_tex'][c]; H+=a2*(A.T@A).toarray(); g+=a2*(A.T@r_tex[:,c])
    A=Z['A_v'][c]; H+=a3*(A.T@sp.diags(wv_[:,c])@A).toarray(); g+=a3*(A.T@(wv_[:,c]*r_v[:,c]))
SH=sum(Z['SHROW']); NX=sum(Z['NXROW']); RN=np.atleast_2d(Z['Rnx']).sum(1); AC=SH[None,:]-opt['margin']*NX; BC=opt['margin']*RN-Z['Rsh'].sum()
ban=set(opt['ban'].split(',')) if opt['ban'] else set()
lamps={}
for k,(n,t) in enumerate(labels):
    if n not in ban: lamps.setdefault(n,[]).append(k)
w=np.zeros(K); f=lambda w:0.5*w@H@w-g@w
for it in range(10):
    ch=0
    for n,ks in lamps.items():
        cur=[k for k in ks if w[k]]; base=w.copy(); base[ks]=0
        best=(f(base),None)
        for k in ks:
            t=base.copy(); t[k]=1
            if (AC@t<BC).any(): continue
            v=f(t)+opt['cost']
            if v<best[0]-1e-12: best=(v,k)
        new=[best[1]] if best[1] is not None else []
        if new!=cur: ch+=1
        w=base
        if best[1] is not None: w[best[1]]=1
    print('pass',it,'changes',ch,'objective %.5f'%f(w))
    if not ch: break
def pred(x):
    e=np.stack([(r_tri[:,:,c].reshape(-1)-Z['A_tri'][c]@x) for c in range(3)],1); t1=np.sqrt((e**2).mean(0)).mean()
    e=np.stack([r_tex[:,c]-Z['A_tex'][c]@x for c in range(3)],1); t2=np.sqrt((e**2).mean(0)).mean()
    e=np.stack([r_v[:,c]-Z['A_v'][c]@x for c in range(3)],1); t3=np.abs(e).mean(); return t1,t2,t3
print('model: by tri %.4f -> %.4f; texels %.4f -> %.4f; vrcolors(matched) %.4f -> %.4f'%tuple(np.array([pred(np.zeros(K)),pred(w)]).T.reshape(-1)))
sel={labels[k][0]:labels[k][1] for k in np.flatnonzero(w)}
from collections import Counter; print('chosen',len(sel),Counter(sel.values()))
# data file
src={t:p.split(':')[1] if ':' in p else os.path.dirname(p.split(':')[0])+'/we02multi02.txt' for t,p in Z['srcs'].items()} if False else None
import os
srcs={t:(p.split(':')[1] if ':' in p else os.path.join(os.path.dirname(p),'we02multi02.txt')) for t,p in Z['srcs'].items()}
CUR=opt.get('cur','/home/user/src/data/Worlds/we02multi02.txt')
lines=open(CUR,'rb').read().split(b'\n'); lk={t:{l.split(b' ')[0]:l for l in open(p,'rb').read().split(b'\n') if l and not l.startswith(b'#')} for t,p in srcs.items()}
for i,l in enumerate(lines):
    if l.startswith(b'#') or not l.strip(): continue
    nm=l.split(b' ')[0].decode()
    if nm in sel: lines[i]=lk[sel[nm]][nm.encode()]
open(OUT,'wb').write(b'\n'.join(lines))
pickle.dump(dict(sel=sel,w=w),open(OUT+'.sel','wb'))
