import sys,struct,collections; sys.path.insert(0,'../w5/py'); import wldsrc
def tex(m): return m.raw[1532:1692]
for nm,p in (('live',sys.argv[1]),('srcG','../w2g/srcG/webccolis02.wld'),('designers','D:/unpasm-source/Original_Sources/worlds/webccolis02.wld')):
	C=collections.Counter()
	for s in wldsrc.load(p):
		for m in s.mats:
			for j in set(s.ix[m.first:m.first+m.num]): C[(hex(m.fl),tuple(round(c*255) for c in s.rgba[j][:3]))]+=1
	print(nm,C.most_common(10))
