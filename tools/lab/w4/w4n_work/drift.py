# drift.py <world> <mesh> <vol> <pieces folder>: along a volume's sequence of materials, the size of one step of the running sum against one step of retail's (1 = as fine), least and most within each material
import sys,struct,math; sys.path[:0]=['D:/unpasm-source/Output/meshwork/w5/py','D:/unpasm-source/Output/meshwork/a3w/work','D:/unpasm-source/Output/meshwork/a8w/py']; import wldsrc,wm,sse
w,v,n,d=sys.argv[1],int(sys.argv[2]),sys.argv[3],sys.argv[4]; f=lambda b:struct.unpack('<3f',b); fl=lambda x:struct.unpack('<f',struct.pack('<f',x))[0]
r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/%s_v%03d.ape'%(w,v)); W=struct.unpack('<4f',r.seg[:16])[1:4]; S=[s for s in wldsrc.load(d+'/'+w+'.wld') if s.name==n][0]
E=[math.frexp(x)[1] for x in W]; run=[0.]*3; tot=0; out=[]
for k,m in enumerate(S.mats):
	P=[f(S.pos[i]) for i in S.ix[m.first:m.first+m.num]]; two=struct.unpack_from('<I',m.raw,1684)[0] if 0 else 0
	if w=='we11multi11' and m.raw[8:24].split(b'\0')[0]==b'tem_mesh01': P+=[P[z+c] for z in range(0,len(P),3) for c in(1,0,2)]
	lo=[99]*3; hi=[-99]*3
	for c in P:
		for a in range(3): run[a]=fl(run[a]+c[a]); e=math.frexp(run[a])[1]; lo[a]=min(lo[a],e); hi[a]=max(hi[a],e)
	tot+=len(P); out.append((k,m.raw[8:24].split(b'\0')[0].decode(),len(P)//3,lo,hi,list(run)))
F=[math.frexp(run[a])[1] for a in range(3)]
for o in out: print(o[0],o[1],o[2],'step size x',[('%g'%2.0**(o[3][a]-F[a])) if o[3][a]==o[4][a] else '%g to %g'%(2.0**(o[3][a]-F[a]),2.0**(o[4][a]-F[a])) for a in range(3)],'sum',[round(q) for q in o[5]])
print(tot)
