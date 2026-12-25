# shw.py <wld> <kind>:<item,...> ...: items with their vertex numbers, places, uv, alpha
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]
for q in sys.argv[2:]:
	k,I=q.split(':'); m=s.mats[int(k)]
	for n in map(int,I.split(',')): print(k,n,' '.join('v%d(%.4f,%.4f,%.4f uv %.5f,%.5f a%.2f)'%((i,)+struct.unpack('<3f',s.pos[i])+struct.unpack('<2f',s.uv[i][:8])+(s.rgba[i][3]*255,)) for i in s.ix[m.first+3*n:m.first+3*n+3]))
