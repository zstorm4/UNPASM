# z_cons.py <round folder in> <round folder out>: each rock's reference = the mean places of the other three's orders
import struct, os, sys, collections, subprocess
exec(open('z_iso.py').read().split("NA=sys.argv[1]")[0].replace("sys.argv=['x',path,path]","sys.argv=['x',path,path]"))
IN,OUT=os.environ['CIN'],os.environ['COUT']; N=['gowr_rock a','gowr_rockb','gowr_rockc','gowr_rockd']
src=open('z_iso.py').read(); code=src[src.index("def edges"):src.index("print(best[:3])")].replace("Ta,Tb=A[2],B[2]; ","").split("Ea,Eb=")
ns={'collections':collections}; exec(code[0],ns)
def iso(Ta,Tb):
	d={'Ta':Ta,'Tb':Tb,'edges':ns['edges'],'collections':collections}; exec("Ea,Eb="+code[1].replace("print('welded',len(A[3]),len(B[3]),'faces',len(Ta),len(Tb))",""),d); assert d['best'][1]==len(Ta); return d['best'][3]
L={n:load('%s/%s.ape'%(IN,n)) for n in N}; base=load('s0/APE/gowr_rockb.ape')
# each mesh: place -> (face id of base, corner offset)
O={n:[iso(L[n][2],base[2])[f] for f in range(86)] for n in N}
def dist(x,y):
	at={g:(i,r) for i,(g,r) in enumerate(y)}; return sum(abs(i-at[g][0])+(0 if at[g][1]==r else 2) for i,(g,r) in enumerate(x))
print('distances',' '.join('%s%s:%d'%(a[-1],b[-1],dist(O[a],O[b])) for i,a in enumerate(N) for b in N[i+1:]))
os.makedirs(OUT,exist_ok=True)
for n in N:
	S=collections.defaultdict(float); R=collections.defaultdict(collections.Counter)
	for q in N:
		if q!=n:
			for i,(g,r) in enumerate(O[q]): S[g]+=i; R[g][r]+=1
	new=[]; at={g:(f,r) for f,(g,r) in enumerate(O[n])}
	for g in sorted(S,key=lambda g:(S[g],g)):
		f,r=at[g]; want=R[g].most_common(1)[0][0]; t=L[n][1][f]; k=(want-r)%3; k=(r-want)%3 if False else k
		# base corner c of face g is this face's corner (c - r); this face starts at base corner r; wanted start: base corner 'want'
		new+=[t[k],t[(k+1)%3],t[(k+2)%3]]
	raw=bytearray(open('%s/%s.ape'%(IN,n),'rb').read()); p=len(raw)-20*len(new)
	for q,v in enumerate(new): raw[p+q*20:p+q*20+4]=struct.pack('<I',v)
	open('%s/%s.ape'%(OUT,n),'wb').write(raw)
