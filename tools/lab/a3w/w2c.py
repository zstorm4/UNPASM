import sys;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work')
import wm,struct;from w2b import *
m=wm.load('ret/wecrruins02_v019.ape');n=0
for x in m.mats:
	for k in x.cl:
		v=m.vbs[k.vb]
		if not v['bas']: continue
		o=wm.VT[v['inf']][2]
		for t in wm.tris(m,k)[:3]:
			P=[wm.pos(m,k.vb,i) for i in t];T=[struct.unpack_from('<2f',m.a,v['o']+i*v['st']+o) for i in t]
			R=[struct.unpack_from('<6f',m.a,v['bas']+24*i) for i in t]
			N=[struct.unpack_from('<3f',m.a,v['o']+i*v['st']+12) for i in t]
			nn=face(P);print(k.vb,v['inf'],'uv',T,'n',nn,'N',N[0]);print('  R',R[0],R[1]);print('  C',tb(P,T,nn))
