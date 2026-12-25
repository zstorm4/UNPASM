import sys,struct,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
for f in sys.argv[2:]:
	s=wldsrc.load(f)[0]; t=s.mats[int(sys.argv[1])]; C=collections.Counter()
	for z in range(t.num//3): C[tuple(sorted('%.5f'%s.rgba[i][3] for i in s.ix[t.first+3*z:t.first+3*z+3]))]+=1
	print(f,C.most_common(8))
