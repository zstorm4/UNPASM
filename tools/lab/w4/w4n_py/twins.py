# twins.py <wld> [kinds]: corners of a kind at one place whose normal, UV or alpha differ by next to nothing (one was solved back from cut pieces): pasm would keep both. Backs count with the normal the other way
import sys,struct,collections,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; K=[int(k) for k in sys.argv[2].split(',')] if len(sys.argv)>2 else range(len(s.mats)); f=s.a
for k in K:
	m=s.mats[k]; two=k in K and len(sys.argv)>3; g=collections.defaultdict(dict)
	for n in range(m.num//3):
		for i in s.ix[m.first+3*n:m.first+3*n+3]:
			p=struct.unpack('<3f',s.pos[i]); a=struct.unpack('<3f',s.nrm[i])+struct.unpack('<8f',s.uv[i])+s.rgba[i]; g[tuple(round(x,2) for x in p)].setdefault((p,a),[]).append((n,i))
	for q,h in g.items():
		L=list(h.items())
		for x in range(len(L)):
			for y in range(x):
				(p1,a1),w1=L[x]; (p2,a2),w2=L[y]
				for sg in (1,-1):
					b=tuple(sg*v for v in a2[:3])+a2[3:]; d=[abs(u-v) for u,v in zip(p1+a1,p2+b)]
					if 0<max(d)<.01: print(k,m.raw[8:24].split(b'\0')[0].decode(),q,'items',w1[:3],w2[:3],'side' if sg<0 else '',' '.join('%d:%.9g/%.9g'%(z,(p1+a1)[z],(p2+b)[z]) for z in range(len(d)) if d[z]))
