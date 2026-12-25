import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n); l=wm.load(W+'vol_%s/%s.ape'%(T,n)); k=0
for vb in range(len(r.vbs)):
	a,b=r.vbs[vb],l.vbs[vb]
	if not a['lmc']: continue
	for i in range(a['n']):
		u=struct.unpack_from('<%df'%(2*a['lmc']),r.a,a['lmo']+i*8*a['lmc']); v=struct.unpack_from('<%df'%(2*b['lmc']),l.a,b['lmo']+i*8*b['lmc'])
		if u!=v:
			k+=1
			if k<14: print(vb,i,[round(x,2) for x in wm.pos(r,vb,i)],u,v,[ (x-y)*1024 for x,y in zip(u,v)])
print(k,'vertices')
