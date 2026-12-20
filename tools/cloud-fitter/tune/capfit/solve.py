import pickle,re,numpy as np,scipy.sparse as sp,sys
from scipy.optimize import lsq_linear
cols,tgt,ptmap=pickle.load(open('reach_cols.pkl','rb'))
FIT=re.compile(r'^lm(fit|new)\d+$')
FROZEN=set()  # retail lamps all off-limits anyway
y=tgt.reshape(-1); T0=(y**2).sum(); npt=len(tgt)
def sc(r): r=r.reshape(-1,3); return np.sqrt((r**2).mean(0)).mean()
print('base score %.4f'%sc(y))
def run(lab,keys,tie=False,lo=-0.5,hi=1.0,plo=-1,phi=1):
    C=[];names=[];lb=[];ub=[]
    if tie:
        lam=sorted(set(k[0] for k in keys if k[1]=='s'))
        for n in lam:
            C.append(sum(cols[(n,'s',c)] for c in range(3)).reshape(-1)); names.append((n,'s',-1)); lb.append(lo); ub.append(hi)
        keys=[k for k in keys if k[1]!='s']
    for k in keys:
        C.append(cols[k].reshape(-1)); names.append(k)
        if k[1]=='s': lb.append(lo); ub.append(hi)
        else: lb.append(plo); ub.append(phi)
    J=sp.csc_matrix(np.array(C).T)
    res=lsq_linear(J,y,bounds=(lb,ub),lsmr_tol='auto',max_iter=3000,method="trf",lsq_solver="lsmr")
    r=y-J@res.x
    print('%-45s cols %4d explained %.1f%%  score %.4f -> %.4f (linear prediction)'%(lab,len(C),100*(1-(r**2).sum()/T0),sc(y),sc(r)))
    return names,res.x,J
K=list(cols)
fs=[k for k in K if FIT.match(k[0]) and k[1]=='s']
fp=[k for k in K if FIT.match(k[0]) and k[1]!='s']
rs=[k for k in K if not FIT.match(k[0]) and k[1]=='s']
out={}
out['A']=run('fitted strength (x0.5..x2)',fs,tie=True)
out['B']=run('fitted per-channel colour+strength',fs)
out['C']=run('fitted colour+strength+pos/radius (+-1 step)',fs+fp)
out['D']=run('ALL lamps per channel (retail incl., ref only)',fs+rs)
out['E']=run('ALL incl. positions (ref only)',fs+rs+fp)
pickle.dump({k:(v[0],v[1]) for k,v in out.items()},open('solve_out.pkl','wb'))
from scipy.sparse.linalg import lsmr
for lab,keys in (('unbounded ridge fitted colour',fs),('unbounded ridge fitted colour+pos',fs+fp),('unbounded ridge all+pos',fs+rs+fp)):
    J=sp.csc_matrix(np.array([cols[k].reshape(-1) for k in keys]).T)
    for d in (1.0,10.0):
        x=lsmr(J,y,damp=d,maxiter=5000)[0]; r=y-J@x
        print('%-40s damp %4.0f explained %.1f%% score %.4f  max|coef| %.2f'%(lab,d,100*(1-(r**2).sum()/T0),sc(r),np.abs(x).max()))
