# insts3.py <folder> <world> <sibling .wld> <out> <lead kind>:<object>.<material> ... - <kind>...: instances from lead kinds matched by texture coordinates give each object's place, stretched and turned (an affine map); the other kinds'
# triangles are then found by place, and stand by instance and the sibling's number
import json,sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from uvmap import *; import tie,shutil
def solve(X,Y):
	# least squares by the normal equations, 4 unknowns a column
	A=[[sum(x[i]*x[j] for x in X) for j in range(4)]+[sum(x[i]*y[c] for x,y in zip(X,Y)) for c in range(3)] for i in range(4)]
	for i in range(4):
		p=max(range(i,4),key=lambda r:abs(A[r][i])); A[i],A[p]=A[p],A[i]; v=A[i][i]; A[i]=[q/v for q in A[i]]
		for r in range(4):
			if r!=i: v=A[r][i]; A[r]=[q-v*u for q,u in zip(A[r],A[i])]
	return [row[4:] for row in A]
def app(M,p): return tuple(p[0]*M[0][c]+p[1]*M[1][c]+p[2]*M[2][c]+M[3][c] for c in range(3))
d,w,sf,out=sys.argv[1:5]; a=sys.argv[5:]; lead=[x for x in a[:a.index('-')]]; kinds=[int(x) for x in a[a.index('-')+1:]]
P=load(sf); TS=list(tris(sf)); f=bytearray(open(d+'/'+w+'.wld','rb').read()); S=wldsrc.load(d+'/'+w+'.wld')[0]; I=[]; BE={}
for l in lead:
	k,o=l.split(':'); ob,mt=map(int,o.split('.')); T,U,cls=tie.classes(d+'/'+w+'.wld',int(k)); part=next(v for q,v in P.items() if q[0]==ob and q[1]==mt)
	for r,ms in cls:
		b=fit(U,r,part)
		if b[0]<len(r) or b[0]<.9*len(part): continue
		for m in [{x:x for x in r}]+ms:
			X=[];Y=[]
			for x in r:
				i,rr=b[2][x]
				for c in range(3): X.append(list(TS[i][4][c])+[1]); Y.append(T[m[x]][(3-rr+c)%3])
			
			for turn in range(9):
				o0=[sum(x[c] for x in X)/len(X) for c in range(3)]; M=solve([[x[c]-o0[c] for c in range(3)]+[1] for x in X],Y); M[3]=[M[3][c]-sum(o0[e]*M[e][c] for e in range(3)) for c in range(3)];
				D=[math.dist(app(M,x),y) for x,y in zip(X,Y)]; e=max(D)
				if e<.1 or len(X)<30: break
				# (texture coordinates alike in two places: the worst left out)
				cut=sorted(D)[int(len(D)*.9)]; q=[(x,y) for x,y,dd in zip(X,Y,D) if dd<=cut]; X=[x for x,_ in q]; Y=[y for _,y in q]
			g0=(k,frozenset(m.values())); q=(e,ob,M,sum(m.values())/len(r),int(k)); BE[g0]=min(BE.get(g0,q),q,key=lambda v:v[0])
I=[q[1:] for q in BE.values() if q[0]<.1]; print('instances',[(q[1],round(q[0],3)) for q in BE.values()])
for k in kinds:
	t=S.mats[k]; tex=t.raw[8:24].split(b'\0')[0].lower().decode(); T,U,G=groups(d+'/'+w+'.wld',k); C=collections.defaultdict(list); got={}
	for z,p in enumerate(T): C[tuple(math.floor(sum(q[e] for q in p)/3) for e in range(3))].append(z)
	for n,(ob,M,ps,lk) in enumerate(I):
		c0=0
		for i,x in enumerate(TS):
			if x[1]!=ob or x[0]!=tex: continue
			A=[app(M,p) for p in x[4]]; ce=[sum(p[e] for p in A)/3 for e in range(3)]
			for bx in itertools.product(*[{math.floor(c-.3),math.floor(c+.3)} for c in ce]):
				for z in C.get(bx,()):
					if z in got: continue
					for r in range(3):
						if all(math.dist(A[c],T[z][(c+r)%3])<.25 for c in range(3)): got[z]=(n,i,r); c0+=1; break
	# (what is not where the object would have it, by texture coordinates: into the nearest instance)
	for g in G:
		g=[z for z in g if z not in got]
		if len(g)<6: continue
		R=[]
		for key,part in P.items():
			if key[2]==tex and len(part)<=250 and any(q[0]==key[0] for q in I):
				b=fit(U,g,part)
				if b[0]==len(g): R.append((key,b[2]))
		best=None
		for key,m in R:
			for n,q in enumerate(I):
				if q[0]!=key[0]: continue
				have={v[1] for z,v in got.items() if v[0]==n}
				if have&{v[0] for v in m.values()}: continue
				c1=[sum(sum(p[e] for p in T[z])/3 for z in g)/len(g) for e in range(3)]; pc=[z for z,v in got.items() if v[0]==n]
				c2=[sum(sum(p[e] for p in T[z])/3 for z in pc)/len(pc) for e in range(3)] if pc else app(q[1],[sum(p[e] for x in TS if x[1]==q[0] for p in x[4])/3/sum(1 for x in TS if x[1]==q[0]) for e in range(3)])
				dd=math.dist(c1,c2)
				if best is None or dd<best[0]: best=(dd,n,m)
		if best and best[0]<60: 
			for z,(i,r) in best[2].items(): got[z]=(best[1],i,(3-r)%3)
	rest=[g2 for g in G for g2 in [[z for z in g if z not in got]] if g2]; B=collections.defaultdict(list)
	for z,(n,i,r) in got.items(): B[n].append((i,z,r))
	L=[(sum(z for _,z,_ in v)/len(v),[(z,r) for i,z,r in sorted(v)]) for v in B.values()]+[(sum(g)/len(g),[(z,0) for z in sorted(g)]) for g in rest]; L.sort(key=lambda q:q[0]); nmz=lambda z:('%d#%d'%(I[got[z][0]][0],got[z][0]) if z in got else 'rest%d'%min(next(g for g in rest if z in g)))
	if os.environ.get('BLK'): bo=os.environ['BLK'].split(); L.sort(key=lambda q:bo.index(nmz(q[1][0][0])))
	json.dump([('%d#%d'%(I[got[z][0]][0],got[z][0]) if z in got else 'rest%d'%min(next(g for g in rest if z in g))) for _,v in L for z,r in v],open('x/blk_%d.json'%k,'w'))
	print('kind',k,tex,len(T),'found',len(got),'by instance',[(I[n][0],len(v)) for n,v in sorted(B.items())],'left',[len(g) for g in rest],'begun elsewhere',sum(1 for v in got.values() if v[2])); base=S.voff+188*S.nv
	for n,(z,r) in enumerate([q for _,v in L for q in v]):
		ix=S.ix[t.first+3*z:t.first+3*z+3]; ix=ix[r:]+ix[:r]
		for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*n+c),ix[c])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out)
