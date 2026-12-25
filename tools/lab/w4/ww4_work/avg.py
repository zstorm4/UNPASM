import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm,glob
W='D:/unpasm-source/Output/meshwork/wld/'
for p in sorted(glob.glob(W+'vol_ret/%s_v*.ape'%sys.argv[2])):
	r=wm.load(p); l=wm.load(p.replace('vol_ret','vol_'+sys.argv[1])); n=p[-7:-4]
	for i,(x,y) in enumerate(zip(r.mats,l.mats)):
		if x.avg!=y.avg: a,b=struct.unpack('<3f',x.avg),struct.unpack('<3f',y.avg); print(n,i,x.layers,[len(wm.tris(r,c)) for c in x.cl],a,b,'steps',[struct.unpack('<i',struct.pack('<f',q))[0]-struct.unpack('<i',struct.pack('<f',s))[0] for q,s in zip(b,a)])
