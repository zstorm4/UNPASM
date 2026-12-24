# jsolve.py <mats.pkl> <out.sol> [key=val ...]: bounded ridge least squares on the linear model; weights per measure (relative to its base score)
import sys,pickle,numpy as np,scipy.sparse as sp
from scipy.optimize import minimize
Z=pickle.load(open(sys.argv[1],'rb')); OUT=sys.argv[2]
opt=dict(margin=1.12,fix='lmshoot',fixmove='lmshoot5',wtri=1.0,wtex=0.5,wv=0.5,ls=30.,lp=3.,smin=-0.6,smax=1.0,pmax=1.5,rmax=1.5,only='',top=0,excl='',vl1=1,vd=2.0,curvmax=0.0,excp='',fixall='',vsat=1,big='',bigp=1.0,bigr=2.0)
for a in sys.argv[3:]:
    k,v=a.split('='); opt[k]=type(opt[k])(v) if not isinstance(opt[k],str) else v
labels=Z['labels']; K=len(labels); fit=Z['fit']
r_tri=Z['r_tri']; r_tex=Z['r_tex']; r_v=Z['r_v']; w_tri=Z['w_tri']
s_tri=np.sqrt((r_tri**2).reshape(-1,3).mean(0)).mean(); s_tex=np.sqrt((r_tex**2).mean(0)).mean(); s_v=np.abs(r_v).mean()
N1=r_tri.size; N2=r_tex.size; N3=r_v.size
a1=opt['wtri']/(N1*s_tri**2); a2=opt['wtex']/(N2*s_tex**2); a3=opt['wv']/(N3*s_v**2)
import os
# lampK: vertex-lit rows - L1 measure, so IRLS weights 1/max(|r|,vd) (exact L1 value at the base); channels where pasm's row is
# already 255 get no derivative (the grader's colour is clipped there)
wv_=np.ones_like(r_v)
if opt['vl1']: wv_=1/np.maximum(np.abs(r_v),opt['vd'])
if opt['vsat']:
    zz=np.load('/home/user/work/we02/swarm/lampN/vrmap.npz'); vb=zz['b'][zz['m']>=0].astype(float); vb=Z.get('vb',vb); wv_[(vb>=254)&(r_v>0)]=0
a3=opt['wv']/max((wv_*r_v**2).sum(),1e-9)
hc=sys.argv[1]+'.H_%g_%g_%g_%d_%g_%d.npz'%(opt['wtri'],opt['wtex'],opt['wv'],opt['vl1'],opt['vd'],opt['vsat'])
if os.path.exists(hc): z=np.load(hc); H=z['H']; g=z['g']
else:
    H=np.zeros((K,K)); g=np.zeros(K)
    for c in range(3):
        A=Z['A_tri'][c]; W=sp.diags(w_tri[:,:,c].reshape(-1)); H+=a1*(A.T@W@A).toarray(); g+=a1*(A.T@(w_tri[:,:,c]*r_tri[:,:,c]).reshape(-1))
        A=Z['A_tex'][c]; H+=a2*(A.T@A).toarray(); g+=a2*(A.T@r_tex[:,c])
        A=Z['A_v'][c]; Wv=sp.diags(wv_[:,c]); H+=a3*(A.T@Wv@A).toarray(); g+=a3*(A.T@(wv_[:,c]*r_v[:,c]))
    np.savez(hc,H=H,g=g)
# ridge relative to the curvature scale
reg=np.array([opt['ls'] if l[1]=='s' else opt['lp'] for l in labels])*a1*N1/1e4
lo=np.array([opt['smin'] if l[1]=='s' else -(opt['rmax'] if l[1]=='r' else opt['pmax']) for l in labels]); hi=np.array([opt['smax'] if l[1]=='s' else (opt['rmax'] if l[1]=='r' else opt['pmax']) for l in labels])
act=np.ones(K,bool)
# lampK: lamps that sat at their step limit last round may move further (bigp steps, radius bigr x 10%)
BIG=set(opt['big'].split(',')) if opt['big'] else set()
for k,l in enumerate(labels):
    if l[0] in BIG and l[1] in 'xyz': lo[k]=-opt['bigp']; hi[k]=opt['bigp']
    if l[0] in BIG and l[1]=='r': lo[k]=-opt['bigr']; hi[k]=opt['bigr']
# placed objects (pads): keep every lamp sphere >= 4 units clear after its move and radius change
for k,l in enumerate(labels):
    I=Z['info'][l[0]]; room=I['pad']-4-1.8*(opt['bigp'] if l[0] in BIG else opt['pmax'])*I['st']
    if l[1]=='r':
        hr=room/(0.1*I['r'])
        if hr<hi[k]: hi[k]=hr; lo[k]=min(lo[k],hr)
if opt['only']: keep=set(opt['only'].split(',')); act=np.array([l[0] in keep for l in labels])
if opt['excl']:
    ex=set(opt['excl'].split(','))
    for k,l in enumerate(labels):
        if l[0] in ex or (l[1] in ex): act[k]=False
if opt['excp']:
    ex=set(tuple(e.split(':')) for e in opt['excp'].split(','))
    for k,l in enumerate(labels):
        if (l[0],l[1]) in ex: act[k]=False
if opt['fixall']:
    for k,l in enumerate(labels):
        if l[0] in opt['fixall'].split(','): act[k]=False
nc=0
if opt['curvmax']>0 and Z.get('CURV'):
    for k,l in enumerate(labels):
        cv=Z['CURV'].get((l[0],l[1]))
        if cv and cv[0]>opt['curvmax']: act[k]=False; nc+=1
print('curvature-frozen move/radius parameters:',nc)
lo[~act]=0; hi[~act]=0
if opt['fixmove']:
    for k,l in enumerate(labels):
        if l[0] in opt['fixmove'].split(',') and l[1]!='s': lo[k]=hi[k]=0
if opt['fix']:
    for k,l in enumerate(labels):
        if l[0] in opt['fix'].split(','): lo[k]=hi[k]=0
Hr=H+np.diag(reg)
# shot texel stays the hottest: sum(Rsh + dsh) >= margin x sum(Rnx_i + dnx_i) for the 39 next-hottest texels, growing quadratic penalties
SH=sum(Z['SHROW']); NX=sum(Z['NXROW']); NX=NX if NX.ndim==2 else NX[None,:]; RN=np.atleast_2d(Z['Rnx']).sum(1)
AC=SH[None,:]-opt['margin']*NX; BC=opt['margin']*RN-Z['Rsh'].sum()
mu=np.zeros(len(BC));x=np.zeros(K)
for it in range(15):
    Hp=Hr+(AC.T*mu)@AC; gp=g+AC.T@(mu*(BC+50))
    f=lambda x:(0.5*x@Hp@x-gp@x, Hp@x-gp)
    res=minimize(f,x,jac=True,method='L-BFGS-B',bounds=list(zip(lo,hi)),options=dict(maxiter=5000)); x=res.x
    v=AC@x<BC
    if not v.any(): break
    mu[v]=np.maximum(mu[v]*10,1e-8*np.abs(Hr).max()/np.maximum(1,(AC[v]**2).sum(1))*1e4)
a_c=AC[np.argmin(AC@x-BC)]; b_c=BC[np.argmin(AC@x-BC)]; mu=mu.max()
print('shot texel margin: needs a.x >= %.0f, has %.0f (mu %.2g)'%(b_c,a_c@x,mu))
def pred(x):
    out=[]
    for nm,As,r,N,w in (('tri',Z['A_tri'],r_tri,None,w_tri),('tex',Z['A_tex'],r_tex,None,None),('v',Z['A_v'],r_v,None,None)):
        if nm=='tri':
            e=np.stack([(r[:,:,c].reshape(-1)-As[c]@x) for c in range(3)],1); out.append(np.sqrt((e**2).mean(0)).mean())
        elif nm=='tex':
            e=np.stack([r[:,c]-As[c]@x for c in range(3)],1); out.append(np.sqrt((e**2).mean(0)).mean())
        else:
            e=np.stack([r[:,c]-As[c]@x for c in range(3)],1); out.append(np.abs(e).mean())
    return out
p0=pred(np.zeros(K)); p1=pred(x)
print('linear: by tri %.4f -> %.4f; texels %.4f -> %.4f; vrcolors %.4f -> %.4f'%(p0[0],p1[0],p0[1],p1[1],p0[2],p1[2]))
# per-lamp gain alone (objective drop)
gain={}
for n in fit:
    k=np.array([l[0]==n for l in labels]); xk=np.where(k,x,0); gain[n]=-(0.5*xk@H@xk-g@xk)
rank=sorted(gain,key=lambda n:-gain[n])
tot=-(0.5*x@H@x-g@x)
print('objective drop %.5f (rel units)'%tot)
for n in rank[:40]:
    k=[i for i,l in enumerate(labels) if l[0]==n]; d=x[k]
    if gain[n]<=0: break
    print('  %-10s gain %.5f  s %+.2f/%+.2f/%+.2f  move %+.2f/%+.2f/%+.2f r %+.2f'%(n,gain[n],*d))
pickle.dump(dict(x=x,labels=labels,gain=gain,rank=rank,opt=opt,lin=(p0,p1)),open(OUT,'wb'))
