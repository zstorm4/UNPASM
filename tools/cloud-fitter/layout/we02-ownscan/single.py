import sys,pickle,numpy as np; sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s'); import fc
C=fc.SC['C']; rows=sorted(C.items(),key=lambda kv:kv[1][1])[:int(sys.argv[1])]
base=fc.forecast([])['bytri']; out=[]
for (a,b),(n,g,xy) in rows:
    r=fc.forecast([(a,b)]); out.append((r['bytri']-base,r['proxy'],a,b,n,g,r['changed'],r['maps'],r['per']))
out.sort(key=lambda x:x[0])
pickle.dump(out,open('/home/user/work/we02/swarm/ownQ/ld/single%s.pkl'%fc.R,'wb'))
print('base',base)
for d,px,a,b,n,g,nc,maps,per in out[:45]:
    worst=max(((v[1]-v[0]),i) for i,v in per.items()) if per else (0,0)
    print('%+.4f proxy %.4f  move vis %5d before %5d  raw gain %6.0f texels %3d changed %3d maps %s  worst tri %+.1f (%d)'%(d,px,b,a,g,n,nc,maps,worst[0],worst[1]))
