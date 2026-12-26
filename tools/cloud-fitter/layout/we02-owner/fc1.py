# fc1.py: forecast of the 1768-before-1769 order: row 532's shared texels lit with 1768's plane and normals
import sys, math; sys.path.insert(0,'/home/user/work/we02/swarm/map1P/s'); from post import *; import own
raw=load_ld('/home/user/work/we02/swarm/map1P/s/base.ld')
base={k:texel(v[0]) for k,v in raw.items()}
new=dict(base)
for x in range(607,631):
    if (x,532) not in raw: continue
    s,per=raw[(x,532)]
    _,_,a,_=own.texel(1768,x,532); _,_,b,_=own.texel(1769,x,532,mode='sim')
    new[(x,532)]=texel([s[k]+a[k]-b[k] for k in range(3)])
P0=post(base); P1=post(new)
delta={k:[P1[k][c]-P0[k][c] for c in range(3)] for k in P0 if P1[k]!=P0[k]}
import pickle; pickle.dump(delta,open('/home/user/work/we02/swarm/map1P/s/delta1.pkl','wb'))
print(len(delta),'texels change')
for y in range(527,538): print(y,' '.join('%3d'%P1[(x,y)][0] for x in range(612,634)))
