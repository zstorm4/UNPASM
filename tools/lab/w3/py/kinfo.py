# kinfo.py <whole .wld> <kind>...: what sets the kinds apart
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; K=[int(k) for k in sys.argv[2:]]
for k in K:
	t=s.mats[k]; print(k,t.raw[8:24].split(b'\0')[0],t.num//3,'sh',t.shader,'fl %x'%t.flags,'layers',t.nl)
	if k!=K[0]:
		a=s.mats[K[0]].raw; print('  differs at',[(i,struct.unpack_from('<I',a,i)[0],struct.unpack_from('<I',t.raw,i)[0],round(struct.unpack_from('<f',t.raw,i)[0],4)) for i in range(0,1692,4) if a[i:i+4]!=t.raw[i:i+4]][:20])
	V=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first:t.first+t.num]]
	if V: print('  box',[round(min(v[c] for v in V)) for c in range(3)],[round(max(v[c] for v in V)) for c in range(3)])
