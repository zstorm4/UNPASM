import sys;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work');import wm,struct,collections
exec(open('py/dome.py').read().split("if __name__")[0])
m=wm.load('../ret_raw/godm_bars.ape')
print('seg',struct.unpack('<4f',m.seg),'sph',struct.unpack('<4f',m.sph),struct.unpack('<6f',m.box))
for mi in(0,2,1):
	x=m.mats[mi];c=x.cl[0];T=[tuple(wm.pos(m,c.vb,i) for i in t) for t in wm.tris(m,c)];C=comps(T);print(mi,x.layers,[len(q) for q in C])
	for q in C[:2 if mi else 3]:
		V=sorted(set(p for t in q for p in t));print('  V',[tuple(round(v,4) for v in p) for p in V]);print('  F',[tuple(V.index(p) for p in t) for t in q])
	seq=[next(i for i,q in enumerate(C) if t in q) for t in T];print('  comp seq',''.join('%x'%s for s in seq))
