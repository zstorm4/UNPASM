# show.py <.wld> <texture> <x,y,z> <radius>: triangles of a texture about a place, corners in full
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
p,tex,c,rad=sys.argv[1:5]; c=[float(v) for v in c.split(',')]
for si,s in enumerate(wldsrc.load(p)):
	for mi,t in enumerate(s.mats):
		if t.raw[8:24].split(b'\0')[0].lower().decode()!=tex: continue
		for q in range(t.first,t.first+t.num,3):
			P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[q:q+3]]
			if min(math.dist(x,c) for x in P)>float(rad): continue
			print('seg %d %s mat %d #%d fl %x nl %d'%(si,s.name,mi,(q-t.first)//3,t.fl,t.nl))
			for i in s.ix[q:q+3]: print('   ',' '.join('%.9g'%z for z in struct.unpack('<3f',s.pos[i])),'|',' '.join('%.9g'%z for z in struct.unpack('<3f',s.nrm[i])),'|',' '.join('%.9g'%z for z in struct.unpack('<4f',s.uv[i][:16])),'|',' '.join('%.9g'%z for z in s.rgba[i]))
