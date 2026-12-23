# tridump.py <lmv> <out.pkl>: per triangle: map a, map b, corners, retail & ours mean RGB at the 4 score points
import sys,pickle,numpy as np
sys.argv_save=sys.argv; exec(open('/mnt/project-files/light-fitter-cloud/pasm-setup/lmv_score.py').read().split('for p in sys.argv')[0])
A,Bt,T=load(sys.argv_save[1]); out=[]
for a,b,pos,ua,ub in T:
    xs=[];ys=[]
    for w in B:
        u1=sum(w[k]*ua[2*k] for k in range(3)); v1=sum(w[k]*ua[2*k+1] for k in range(3))
        u2=sum(w[k]*ub[2*k] for k in range(3)); v2=sum(w[k]*ub[2*k+1] for k in range(3))
        xs.append(samp(A[a],u1,v1)); ys.append(samp(Bt[b],u2,v2))
    out.append((a,b,np.array(pos).reshape(4,3),np.array(xs),np.array(ys)))
pickle.dump(out,open(sys.argv_save[2],'wb'))
