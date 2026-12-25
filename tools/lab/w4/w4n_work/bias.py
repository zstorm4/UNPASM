# bias.py <world> <mesh> <vol name> <pieces folder> : retail's segment average against the exact sum of our corners, in steps of the average, beside the noise the float sum makes and what several orders give
import sys,struct,math; sys.path[:0]=['D:/unpasm-source/Output/meshwork/w5/py','D:/unpasm-source/Output/meshwork/a3w/work','D:/unpasm-source/Output/meshwork/a8w/py']; import wldsrc,wm,sse
from fractions import Fraction as Fr
w,v,n,d=sys.argv[1],int(sys.argv[2]),sys.argv[3],sys.argv[4]; f=lambda b:struct.unpack('<3f',b); fl=lambda x:struct.unpack('<f',struct.pack('<f',x))[0]
r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/%s_v%03d.ape'%(w,v)); W=struct.unpack('<4f',r.seg[:16])[1:4]; S=[s for s in wldsrc.load(d+'/'+w+'.wld') if s.name==n][0]; C=[]
for m in S.mats: 
	P=[f(S.pos[i]) for i in S.ix[m.first:m.first+m.num]]; C+=P
	if (m.raw[8+1500:8+1501] and w=='we11multi11' and m.raw[8:24].split(b'\0')[0]==b'tem_mesh01'): C+=[P[z+c] for z in range(0,len(P),3) for c in(1,0,2)]
rc=sse.rcp(float(len(C))); st=[2.0**(math.frexp(x)[1]-24) for x in W]
ex=[sum(Fr(c[a]) for c in C) for a in range(3)]; run=[0.,0.,0.]; pk=[0,0,0]; no=[0,0,0]
for c in C:
	for a in range(3): run[a]=fl(run[a]+c[a]); no[a]+=(2.0**(math.frexp(run[a])[1]-24))**2/12
print(w,v,n,len(C),'retail',W); print('  exact sum off by, in steps',[round(float(Fr(W[a])/Fr(rc)-ex[a])*rc/st[a],1) for a in range(3)],'; order as in the file',[round((run[a]*rc-W[a])/st[a],1) for a in range(3)],'; noise (1 sigma)',[round(no[a]**.5*rc/st[a],1) for a in range(3)],'; one step of the sum',[st[a]/rc for a in range(3)])
