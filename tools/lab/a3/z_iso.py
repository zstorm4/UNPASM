import sys, struct, collections
def load(path):
	sys.argv=['x',path,path]; d={}
	src = open('py/artdiff.py').read().replace('\nmain()\n', '\n'); exec(src,d)
	d['SZ']=d['sizes'](path); nm,sk,M,V,I=d['rd'](path)[0]; f,n=struct.unpack_from('<2I',M[0],1524); a=I[f:f+n]
	P=[struct.unpack_from('<3f',v,0) for v in V]; W={}; w=[W.setdefault(p,len(W)) for p in P]
	T=[tuple(a[k:k+3]) for k in range(0,n,3)]; return P,T,[tuple(w[i] for i in t) for t in T],W
NA=sys.argv[1]; NB=sys.argv[2] if len(sys.argv)>2 else 's0/APE/gowr_rockb.ape'
A=load('../a1m/sw2ape/%s.ape'%NA); B=load(NB)
def edges(T):
	E=collections.defaultdict(list)
	for f,t in enumerate(T):
		for k in range(3): E[(t[k],t[(k+1)%3])].append((f,k))
	return E
Ta,Tb=A[2],B[2]; Ea,Eb=edges(Ta),edges(Tb); print('welded',len(A[3]),len(B[3]),'faces',len(Ta),len(Tb))
best=(0,)
for s in range(3*len(Tb)):
	fb,r=divmod(s,3); m={0:(fb,r)}; vm={}; q=[0]; ok=0; bad=0
	while q:
		f=q.pop(); g,r0=m[f]
		for k in range(3):
			va=Ta[f][k]; vb=Tb[g][(k+r0)%3]
			if vm.setdefault(va,vb)!=vb: bad+=1
		if bad>6: break
		for k in range(3):
			ea=Ea.get((Ta[f][(k+1)%3],Ta[f][k]),[]); eb=Eb.get((Tb[g][(k+r0+1)%3],Tb[g][(k+r0)%3]),[])
			if len(ea)==1 and len(eb)==1 and ea[0][0] not in m: m[ea[0][0]]=(eb[0][0],(eb[0][1]-ea[0][1])%3); q.append(ea[0][0])
	if len(m)-bad*3>best[0]: best=(len(m)-bad*3,len(m),bad,m)
print(best[:3]); m=best[3]
print(' '.join('%d:%d+%d'%(f,*m[f]) if f in m else '%d:-'%f for f in range(len(Ta))))
if len(sys.argv)>=1 and len(OUT:=__import__('os').environ.get('ISO_OUT',''))>0:
	raw=bytearray(open(NB,'rb').read()); TB=B[1]; at=len(raw)-60*len(TB)
	new=[]
	for f in range(len(Ta)):
		g,r=m[f]; t=TB[g]; new+=[t[r],t[(r+1)%3],t[(r+2)%3]]
	for q,v in enumerate(new): raw[at+q*20:at+q*20+4]=struct.pack('<I',v)
	open(OUT,'wb').write(raw); print('written',OUT)
