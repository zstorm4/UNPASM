# pairvote.py <bake> <old.ld> <new.ld> <own pkl>: every texel whose first toucher differs between the two orders; per (old owner,
# new owner) pair, the summed |sim - pasm| under each order (post-processed), so which order pasm's bake agrees with
import sys,pickle,numpy as np,collections
sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s'); from own import Own
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
O=pickle.load(open(sys.argv[4],'rb'))
def post(R,h):
    r=np.clip(np.round(R+2.55),0,255).astype(np.int64); r[~h]=0; r[h&(r.sum(2)==0)]=[1,0,0]; return np.maximum(blur(grow(r)),16).astype(float)
Lo=LD(sys.argv[2]); Ln=LD(sys.argv[3]); Ro=Lo.raw(); Rn=Ln.raw()
So={m:post(Ro[m],Lo.HAS[m]) for m in Ro}; Sn={m:post(Rn[m],Ln.HAS[m]) for m in Rn}
V=collections.defaultdict(lambda:[0,0.,0.])
for xy,L in O.cov.items():
    if len(L)<2: continue
    a=O.owner(xy,0); b=O.owner(xy,1)
    if a==b: continue
    m,x,y=xy; p=O.B[m][y,x]
    v=V[(a,b,m)]; v[0]+=1; v[1]+=np.abs(So[m][y,x]-p).sum(); v[2]+=np.abs(Sn[m][y,x]-p).sum()
tot=np.array([0.,0.]); good=bad=0
rows=sorted(V.items(),key=lambda kv:kv[1][2]-kv[1][1])
for (a,b,m),(n,eo,en) in rows:
    tot+=[eo,en]
    if en<eo-n*3: good+=1
    elif en>eo+n*3: bad+=1
print('pairs %d: new better by >3/texel %d, worse %d; summed |err| old %.0f new %.0f'%(len(V),good,bad,tot[0],tot[1]))
print('most improved:'); [print('  old %5d new %5d map %2d texels %3d  err/texel old %.1f new %.1f'%(a,b,m,n,eo/n,en/n)) for (a,b,m),(n,eo,en) in rows[:15]]
print('most worsened:'); [print('  old %5d new %5d map %2d texels %3d  err/texel old %.1f new %.1f'%(a,b,m,n,eo/n,en/n)) for (a,b,m),(n,eo,en) in rows[::-1][:25]]
