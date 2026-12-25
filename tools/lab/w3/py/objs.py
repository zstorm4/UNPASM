# objs.py <sibling .wld>: its objects (segments): number, name, triangles, box, textures
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
i=0
for k,s in enumerate(wldsrc.load(sys.argv[1])):
	P=[struct.unpack('<3f',x) for x in s.pos]; n=sum(t.num for t in s.mats)//3
	print(k,getattr(s,'name',''),n,'from',i,[round(min(p[c] for p in P)) for c in range(3)],[round(max(p[c] for p in P)) for c in range(3)],' '.join('%s:%d'%(t.raw[8:24].split(b'\0')[0].decode('latin1'),t.num//3) for t in s.mats)[:150]); i+=n
