import sys,struct,collections,glob
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
W='D:/unpasm-source/Output/meshwork/wld/'; D=collections.defaultdict(collections.Counter)
for T in('ret',sys.argv[1]):
	for p in sorted(glob.glob(W+'vol_%s/%s_v*.ape'%(T,sys.argv[2]))):
		m=wm.load(p)
		for x in m.mats:
			for c in x.cl:
				v=m.vbs[c.vb]
				if not v['bas']: D[(x.layers,x.shader[2],x.key.hex())][T+' none']+=1; continue
				s={i for t in wm.tris(m,c) for i in t}
				for i in s:
					q=struct.unpack_from('<6f',m.a,v['bas']+24*i); D[(x.layers,x.shader[2],x.key.hex())][T+(' zero' if not any(q) else ' default' if q==(0,0,1,1,0,0) else ' real')]+=1
for k,v in sorted(D.items()): print(k,dict(v))
