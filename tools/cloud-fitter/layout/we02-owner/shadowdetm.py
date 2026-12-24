# shadowdet.py: shared map-1 texels where the sim's raw light (current owner) is far below every covering triangle's unshadowed model
# and retail is brighter than ours: a sample extrapolated into a neighbour / shadowed where another owner would be lit
import pickle, collections, numpy as np, sys
sys.path.insert(0,'/home/user/work/we02/swarm/map1P/s'); import post
post.X0,post.X1,post.Y0,post.Y1=0,1024,0,1024
out,info=pickle.load(open('/home/user/work/we02/swarm/map1P/s/shared%s.pkl'%sys.argv[1],'rb')); import shared_lite as SL; SL.info=info
# all shared texels, not only spread>=12: rebuild quickly from shared_lite cov
import shared_lite as SL
cov=collections.defaultdict(list)
for t in info:
    for xy in SL.cov_of(t): cov[xy].append(t)
raw=post.load_ld('/home/user/work/we02/swarm/map1P/s/base.ld',tex='%04d2multi02'%int(sys.argv[1]))
sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv'); M=int(sys.argv[1]); w,h=T[M]
RET=np.frombuffer(I[M],np.uint8).reshape(h,w,3).astype(float); OUR=np.frombuffer(I[na+M],np.uint8).reshape(h,w,3).astype(float)
G=collections.defaultdict(list)
for xy,L in cov.items():
    if len(L)<2 or xy not in raw: continue
    s=np.array(raw[xy][0]); vals={t:SL.val(t,*xy) for t in L}; mx=max(v.sum() for v in vals.values())
    if mx<30 or s.sum()>0.3*mx: continue
    r=RET[xy[1],xy[0]]; o=OUR[xy[1],xy[0]]
    if r.sum()-o.sum()<20: continue
    G[tuple(sorted(L))].append((xy,s,vals,r,o))
rows=[]
for k,lst in G.items():
    best={t:sum(np.abs(np.maximum(v[2][t]+2.55,16)-v[3]).sum() for v in lst) for t in k}; b=min(best,key=best.get)
    cur=sum(np.abs(v[4]-v[3]).sum() for v in lst); rows.append((cur-best[b],k,b,len(lst),lst))
rows.sort(key=lambda r:-r[0])
for g,k,b,n,lst in rows[:15]:
    print('gain %.0f: tris %s, %d texels %s..., retail looks like %d (lit); e.g. %s sim %s ret %s ours %s model %s'%(g,k,n,lst[0][0],b,lst[0][0],lst[0][1].astype(int),lst[0][3].astype(int),lst[0][4].astype(int),{t:v.astype(int).tolist() for t,v in lst[0][2].items()}))
