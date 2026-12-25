import sys,struct,collections; sys.path.insert(0,'../w5/py'); import wldsrc
h=lambda f:struct.pack('>f',f).hex()
for w in ('wecffacty01',):
	for nm,p in (('designers','D:/unpasm-source/Original_Sources/worlds/%s.wld'%w),('srcG','../w2g/srcG/%s.wld'%w)):
		C=collections.Counter(); A=collections.Counter()
		for s in wldsrc.load(p):
			for c in s.rgba: C[(h(c[0]),'%.6f'%(c[0]*255))]+=1; A[(h(c[3]),'%.6f'%(c[3]*255))]+=1
		print(nm,C.most_common(6)); print('   alpha',A.most_common(5))
	print('30/255 =',h(30/255),' 30*(1/255 as float) =',h(30*struct.unpack('<f',struct.pack('<f',1/255))[0]))
