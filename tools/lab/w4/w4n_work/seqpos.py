import sys,struct,math; sys.path[:0]=['D:/unpasm-source/Output/meshwork/w5/py','D:/unpasm-source/Output/meshwork/a3w/work','D:/unpasm-source/Output/meshwork/a8w/py']; import wldsrc,wm,sse,array
w,v,n,d=sys.argv[1],int(sys.argv[2]),sys.argv[3],sys.argv[4]
r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/%s_v%03d.ape'%(w,v)); W=struct.unpack('<4f',r.seg[:16])[1:4]; S=[s for s in wldsrc.load(d+'/'+w+'.wld') if s.name==n][0]
B=[]
for k,m in enumerate(S.mats): B.append((k,m.raw[8:24].split(b'\0')[0].decode(),m.fl,m.shader,[struct.unpack('<3f',S.pos[i]) for i in S.ix[m.first:m.first+m.num]]))
for b in B: print(b[0],b[1],'fl%x'%b[2],'shader',b[3],'order',struct.unpack_from('<i',S.mats[b[0]].raw,1532+0)[0],struct.unpack_from('<3i',S.mats[b[0]].raw,1532+4),len(b[4])//3,end=' | ')
print(); N=sum(len(b[4]) for b in B); rc=sse.rcp(float(N)); st=[2.0**(math.frexp(x)[1]-24) for x in W]; P=struct.Struct('<f')
def off(seq):
	o=[]
	for a in range(3):
		s=array.array('f',[0.0])
		for b in seq:
			for c in b[4]: s[0]=s[0]+c[a]
		o.append(round((P.unpack(P.pack(s[0]*rc))[0]-W[a])/st[a]))
	return o
print('now',off(B)); U=[b for b in B if b[2]&1]; D=[b for b in B if not b[2]&1]
import itertools
res=[]
for b in U:
	R=[x for x in B if x is not b]
	for i in range(len(R)+1): o=off(R[:i]+[b]+R[i:]); res.append((sum(math.log2(1+abs(q)) for q in o),b[0],i,o))
if len(U)==2:
	for i in range(len(D)+1):
		for j in range(i,len(D)+1):
			for x,y in (U,U[::-1]): o=off(D[:i]+[x]+D[i:j]+[y]+D[j:]); res.append((sum(math.log2(1+abs(q)) for q in o),(x[0],y[0]),(i,j),o))
res.sort(key=lambda q:q[0]); print(*res[:14],sep='\n')
print('kind at place 8:',[q for q in res if q[1]==9 and q[2] in(8,9)])
