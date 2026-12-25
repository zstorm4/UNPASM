import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; t=s.mats[int(sys.argv[2])]
for z in map(int,sys.argv[3:]): print(z,[tuple(round(v,4) for v in struct.unpack('<3f',s.pos[i])) for i in s.ix[t.first+3*z:t.first+3*z+3]])
