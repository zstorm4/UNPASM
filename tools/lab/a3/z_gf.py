import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work');import wm
import glob
m=wm.load(glob.glob('../ret_raw/gf_shield02*')[0]);print(m.box.hex(),struct.unpack('<4f',m.sph),[struct.unpack('<4f',m.seg)])
S=[]
for x in m.mats:
	print(x.shader,x.layers,struct.unpack('<3f',x.avg),[ (c.vb,c.ib,c.list,len(c.strips)) for c in x.cl])
	t=[tuple(wm.pos(m,c.vb,i) for i in t) for c in x.cl for t in wm.tris(m,c)];S.append(t);print(len(t),len(set(tuple(sorted(q)) for q in t)))
for a in range(len(S)): print([len(set(tuple(sorted(q)) for q in S[a])&set(tuple(sorted(q)) for q in S[b])) for b in range(len(S))], S[a]==S[0])
import collections
for a in (0,1):
	V=collections.Counter(p for q in S[a] for p in q);print(len(V),collections.Counter(V.values()))
	for ax in range(3): print(ax,sorted(collections.Counter(p[ax] for p in V).items())[:16],len(set(p[ax] for p in V)))
