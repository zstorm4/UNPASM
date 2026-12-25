import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; k=int(sys.argv[2]); t=s.mats[k]
for z in range(t.num//3):
	print(z,'  '.join(','.join('%.4f'%c for c in struct.unpack('<3f',s.pos[i])) for i in s.ix[t.first+3*z:t.first+3*z+3]))
