# jgreedy.py <mats> <H npz> <out prefix> <kinds e.g. s or sxyzr> <N,N,..> [ls] [lp] [pmax]: greedy forward lamp selection on the quadratic model,
# then a bounded solve restricted to the first N lamps; writes <prefix>_N.sol (same format as jsolve)
import sys,pickle,numpy as np
from scipy.optimize import minimize
Z=pickle.load(open(sys.argv[1],'rb')); z=np.load(sys.argv[2]); H=z['H']; g=z['g']; P=sys.argv[3]; kinds=set(sys.argv[4]); Ns=[int(v) for v in sys.argv[5].split(',')]
ls=float(sys.argv[6]) if len(sys.argv)>6 else 30.; lp=float(sys.argv[7]) if len(sys.argv)>7 else 10.; pmax=float(sys.argv[8]) if len(sys.argv)>8 else 0.5
labels=Z['labels']; fit=Z['fit']; r_tri=Z['r_tri']
N1=r_tri.size; s_tri=np.sqrt((r_tri**2).reshape(-1,3).mean(0)).mean(); a1=1/(N1*s_tri**2)
reg=np.array([ls if l[1]=='s' else lp for l in labels])*a1*N1/1e4
use=np.array([l[1] in kinds for l in labels])
Hr=H+np.diag(reg)
cols={n:np.array([k for k,l in enumerate(labels) if l[0]==n and use[k]]) for n in fit}
# forbid shooting lamps' moves (the shot's texel) - scale only for lmshoot
for n in ('lmshoot',):
    cols[n]=np.array([k for k in cols[n] if labels[k][1]=='s'])
sel=[];order=[];gains=[]
def drop(idx):
    x=np.linalg.solve(Hr[np.ix_(idx,idx)],g[idx]); return 0.5*g[idx]@x
cur=0
for step in range(max(Ns)):
    best=None
    for n in fit:
        if n in order or len(cols[n])==0: continue
        idx=np.concatenate([cols[m] for m in order+[n]]); d=drop(idx)
        if best is None or d>best[1]: best=(n,d)
    order.append(best[0]); gains.append(best[1]-cur); cur=best[1]
print('greedy order:'); print(' '.join('%s(+%.4f)'%(n,gg) for n,gg in zip(order,gains)))
lo=np.array([-0.6 if l[1]=='s' else (-1.0 if l[1]=='r' else -pmax) for l in labels]); hi=np.array([1.0 if l[1]=='s' else (1.0 if l[1]=='r' else pmax) for l in labels])
for N in Ns:
    idx=np.concatenate([cols[m] for m in order[:N]]); act=np.zeros(len(labels),bool); act[idx]=True
    l2=np.where(act,lo,0); h2=np.where(act,hi,0)
    res=minimize(lambda x:(0.5*x@Hr@x-g@x,Hr@x-g),np.zeros(len(labels)),jac=True,method='L-BFGS-B',bounds=list(zip(l2,h2)),options=dict(maxiter=5000))
    x=res.x; gain={n:0 for n in fit}
    print('N=%d objective drop %.4f'%(N,-(0.5*x@H@x-g@x)))
    pickle.dump(dict(x=x,labels=labels,gain=gain,rank=order[:N],opt=dict(N=N,kinds=sys.argv[4])),open('%s_%d.sol'%(P,N),'wb'))
