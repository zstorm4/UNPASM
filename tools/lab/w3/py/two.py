import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,b=wldsrc.load('D:/unpasm-source/Original_Sources/worlds/werrreactr1.wld'),wldsrc.load('N11/we09multi09.wld')
m1,m2=b[0].mats[29].raw,b[0].mats[28].raw   # bub two sided? strip copr
import collections
# find the two-sided byte: differs between known two-sided (29) and one-sided (27)
for t,lab in [(a[47].mats[0],'S47'),(a[48].mats[0],'S48'),(b[0].mats[29],'k29'),(b[0].mats[38],'k38'),(b[0].mats[27],'k27')]:
	print(lab,t.shader,t.num//3,'%x'%t.fl,[struct.unpack_from('<I',t.raw,o)[0] for o in range(24+0,24+0+0,4)],{o:struct.unpack_from('<I',t.raw,o)[0] for o in range(200,280,4) if struct.unpack_from('<I',t.raw,o)[0]})
x,y=b[0].mats[29].raw,b[0].mats[27].raw; print([(o,struct.unpack_from('<I',x,o)[0],struct.unpack_from('<I',y,o)[0]) for o in range(200,420,4) if x[o:o+4]!=y[o:o+4]])
