import sys;sys.path.insert(0,'.');import wm,struct
r=wm.load('ret/we_1victory_v001.ape');l=wm.load('live/we_1victory_v001.ape')
c=r.mats[5].cl[1];d=l.mats[5].cl[1]
P=lambda m,c,i:tuple(round(x,4) for x in wm.pos(m,c.vb,i))
tr=[tuple(P(r,c,i) for i in t) for t in wm.tris(r,c)];tl=[tuple(P(l,d,i) for i in t) for t in wm.tris(l,d)]
key=lambda t:tuple(sorted(t))
print(c.list,c.strips,d.list,d.strips)
ix={}
for i,t in enumerate(tl): ix.setdefault(key(t),[]).append(i)
print([ix[key(t)].pop(0) for t in tr])
print(tr[:3])
