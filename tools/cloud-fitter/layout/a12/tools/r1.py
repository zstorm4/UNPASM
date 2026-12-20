import sys; sys.path.insert(0,'tools')
from rorder import *
vol=int(sys.argv[2]); L=8.8; W0,H0=int(sys.argv[3]),int(sys.argv[4])
R=load(sys.argv[1],vol)
G=retail_groups(R)
# our charts
ours=collections.OrderedDict()
for i,r in enumerate(R): ours.setdefault(int(r['chart']),[]).append(i)
gset={frozenset(g):g for g in G}
info=[]
for g in G:
    rows=[R[i] for i in g]
    (u,v,du,dv),w,h=placement(rows,L)
    info.append(dict(g=sorted(g),u=u,v=v,w=w,h=h,bad=(du>0.35 or dv>0.35 or abs(u-round(u))>0.3 or abs(v-round(v))>0.3)))
print('retail groups',len(G),'bad',sum(x['bad'] for x in info))
for x in info:
    if x['bad']: print('BAD',[R[i]['key'] for i in x['g']][:6],x['u'],x['v'])
