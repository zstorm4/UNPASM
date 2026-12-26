# fcg.py out.pkl x0 x1 y0 y1 new:old [new:old...]: forecast of giving texels shared by tris new and old to new (map 1)
import sys, math, pickle; sys.path.insert(0,'/home/user/work/we02/swarm/map1P/s'); import post, shared_lite as SL
outp=sys.argv[1]; post.X0,post.X1,post.Y0,post.Y1=map(int,sys.argv[2:6]); pairs=[tuple(map(int,a.split(':'))) for a in sys.argv[6:]]
raw=post.load_ld('/home/user/work/we02/swarm/map1P/s/base.ld')
base={k:post.texel(v[0]) for k,v in raw.items()}; new=dict(base)
for nw,od in pairs:
    for xy in SL.cov_of(nw)&SL.cov_of(od):
        if xy not in raw: continue
        a=SL.val(nw,*xy); b=SL.val(od,*xy); s=raw[xy][0]
        new[xy]=post.texel([s[k]+a[k]-b[k] for k in range(3)])
        print(xy,'sim',[int(c) for c in s],'model old',[int(c) for c in b],'new',[int(c) for c in a])
P0=post.post(base); P1=post.post(new)
delta={k:[P1[k][c]-P0[k][c] for c in range(3)] for k in P0 if P1[k]!=P0[k]}
pickle.dump(delta,open(outp,'wb')); print(len(delta),'texels change')
