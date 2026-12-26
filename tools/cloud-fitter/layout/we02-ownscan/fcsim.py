# fcsim.py <cand ld> [moves pkl n]: forecast = pasm r56-d .lmv + post(sim cand) - post(sim base r56new) on every map; by triangle,
# all-texels proxy, per-triangle changes, pad check; with moves, the scan forecast too (texel owners only, no edge links)
import sys,math,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s'); import fc
from simlib import LD
L=LD(sys.argv[1]); R=L.raw()
O=list(fc.B); nch=0
for m in R:
    d=fc.post(R[m],L.HAS[m])-fc.postbase(m)
    if np.abs(d).max()>0: nch+=1; O[m]=np.clip(fc.B[m]+d,0,255)
sq=fc.BSQ.copy(); per={}
for i,(b,tb,ta) in enumerate(fc.TAPS):
    s=((fc.tv(O[b],tb)-fc.RT[i])**2).sum(0)
    if np.abs(s-fc.BSQ[i]).sum()>1e-6: per[i]=(math.sqrt(fc.BSQ[i].sum()/12),math.sqrt(s.sum()/12))
    sq[i]=s
bt=np.sqrt(sq.sum(0)/(4*len(fc.T))).mean()
print('%s: forecast by triangle %.4f (from %.4f), all texels proxy %.4f (from %.4f); %d maps changed, %d triangles changed'%(sys.argv[1].split('/')[-1],bt,np.sqrt(fc.BSQ.sum(0)/(4*len(fc.T))).mean(),fc.proxy(O),fc.proxy(fc.B),nch,len(per)))
d=sorted(per.items(),key=lambda kv:kv[1][1]-kv[1][0])
print('  better:',', '.join('%d %.1f->%.1f'%(i,a,b) for i,(a,b) in d[:20]))
print('  worse :',', '.join('%d %.1f->%.1f'%(i,a,b) for i,(a,b) in d[::-1][:12] if b>a))
print('  triangles better by >1: %d, worse by >1: %d'%(sum(1 for a,b in per.values() if b<a-1),sum(1 for a,b in per.values() if b>a+1)))
PADS=np.array([(-31.5,-7.6,78.2),(-226.8,-2.4,-17.3)])
for p in PADS:
    mx=0
    for i,(a,b) in per.items():
        c=np.array(fc.T[i][2][3:12]).reshape(3,3)
        if np.linalg.norm(c-p,axis=1).min()<14 or np.linalg.norm(c.mean(0)-p)<14: mx=max(mx,abs(b-a))
    print('  pad %s: max change of a triangle within 14 units %.3f'%(tuple(p),mx))
pickle.dump({'per':per,'bytri':bt,'proxy':fc.proxy(O)},open(sys.argv[1]+'.fc.pkl','wb'))
if len(sys.argv)>3:
    M=pickle.load(open(sys.argv[2],'rb'))[:int(sys.argv[3])]; r=fc.forecast(M); print('  scan forecast (owners only): by triangle %.4f proxy %.4f'%(r['bytri'],r['proxy']))
