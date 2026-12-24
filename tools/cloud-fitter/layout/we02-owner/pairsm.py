import sys, pickle, collections, numpy as np
out,info=pickle.load(open('/home/user/work/we02/swarm/map1P/s/shared%s.pkl'%sys.argv[1],'rb'))
print(len(info),'map-1 triangles matched')
G=collections.defaultdict(list)
for (xy,L2,vals,ret,our) in out: G[tuple(sorted(L2))].append((xy,vals,ret,our))
rows=[]
for k,lst in G.items():
    er={i:0.0 for i in k}; eo={i:0.0 for i in k}
    for xy,vals,ret,our in lst:
        for i in k:
            p=np.maximum(vals[i]+2.55,16); er[i]+=np.abs(p-ret).sum(); eo[i]+=np.abs(p-our).sum()
    br=min(er,key=er.get); bo=min(eo,key=eo.get)
    rows.append((br!=bo, er[bo]-er[br], k, len(lst), br, bo, lst))
rows.sort(key=lambda r:(-r[0],-r[1]))
for r in rows[:30]:
    flag,gain,k,n,br,bo,lst=r
    xs=[a[0][0] for a in lst]; ys=[a[0][1] for a in lst]
    P=info[k[0]][0]
    print('%s pair %s: %d texels (x %d-%d, y %d-%d); retail looks like %d, pasm like %d; |ret-pred| gain %.0f; at %s'%('DIFF' if flag else 'same',k,n,min(xs),max(xs),min(ys),max(ys),br,bo,gain,tuple(round(c,1) for c in P[0])))
