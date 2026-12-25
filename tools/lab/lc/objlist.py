# objlist.py <source .wld> <old objx.csv> <out.csv> : the placed objects' triangles as pasm's lightmapper lists them (ApeToWorldFile.cpp 640-690, LightMapGen.cpp 838-880): static, not NO_LM_USE;
# mesh kinds last found first, instances last first; each mesh's segments, materials in KongDef.cpp AddMatToSeg's order, two-sided backs after each material, zero-area ones out. Names and masks from the old list by place.
# A "noblock" object (flag 0x10000) is listed with "!" before its name: in the tree, stopping nothing.
import sys,struct,collections,os; U=struct.unpack_from; F=lambda x:struct.unpack('<f',struct.pack('<f',x))[0]
import geocmp
T2={2,5,8,16,18,20,21,22,23,29,30,31}; APE='D:/unpasm-source/Output/meshwork/LC/Local/APE/'
def mesh(p):
	a=open(p,'rb').read(); nB,nV,nL,nP,nO,nF,nS,nSh=U('<8H',a,32); o=132+nB*176+nL*228
	for i in range(nO): o+=112+U('<I',a,o+68)[0]
	o+=nF*44
	for i in range(nSh): o+=88+U('<I',a,o+68)[0]
	o+=nV*74792+nP*124; R=[]
	for s in range(nS):
		nm,nv,ni=U('<3I',a,o+20); o+=48; M=[a[o+i*1692:o+(i+1)*1692] for i in range(nm)]; o+=nm*1692; V=o; o+=nv*188; I=o; o+=ni*20; K=collections.OrderedDict()
		for m in M:
			b=bytearray(m); b[1524:1532]=b'\0'*8; fi,n=U('<2I',m,1524); L=K.setdefault(bytes(b),[])
			for t in range(fi,fi+n,3):
				v=[U('<3f',a,V+188*U('<I',a,I+20*(t+k))[0]) for k in range(3)]
				if any(sum((F(x-y))**2 for x,y in zip(v[i],v[j]))<1e-8 for i,j in ((0,1),(1,2),(2,0))): continue
				L.append(v)
		Q=[]
		for k,L in K.items():
			sh=U('<i',k,1540)[0]; od=U('<I',k,1536)[0]; tr=sh in T2; i=next((i for i,x in enumerate(Q) if ((x[0] and od>x[1]) if tr else (x[0] or od>x[1]))),len(Q)); Q.insert(i,(tr,od,k,L))
		for tr,od,k,L in Q:
			tg=k[8:24].split(b'\0')[0].decode('latin1').lower() if U('<i',k,1540)[0] in (1,2,5,7,8,10,12,16,29,30) else ''
			R+=[(v,tg) for v in L]
			if k[173]: R+=[([v[1],v[0],v[2]],tg) for v in L]
	return R
LV=None
def passof(n,_c={}):
	# 1 - alpha of the texture's top-left texel, the texture found as pasm's lightmapper searches (greymask.py's folders); None = not found
	global LV
	if n in _c: return _c[n]
	if LV is None: exec(open('D:/unpasm-source/Work5/t3/cs/greymask.py').read().split("mode=sys.argv")[0],globals()); LV=1
	f=find('D:/unpasm-source/Output/meshwork/LC/Local',n); c=corner(f) if f else None; _c[n]=None if c is None else 1-c[3]/255; return _c[n]
def maskof(tg,r):
	if tg:
		p=passof(tg)
		if p is not None: return '%r,%r,%r'%(p,p,p) if p>0 else '-1,-1,-1'
	return ','.join(r[2]) if r and len(r[2])==3 else '-1,-1,-1'
def run(src,old,out,skip=lambda o:False,order=None):
	O,_=geocmp.rd(src); N=collections.OrderedDict(); rk=lambda q:tuple(sorted(tuple(round(x*20) for x in v) for v in q)); D=collections.defaultdict(list); nm={}
	for l in open(old).read().split('\n')[1:]:
		f=l.split(',')
		if len(f)<11: continue
		v=list(map(float,f[2:11])); D[rk((v[:3],v[3:6],v[6:]))].append((f[0],f[1],f[11:14]))
	for i,o in enumerate(O):
		if not o[1]&1 or o[1]&0x8000 or not os.path.exists(APE+o[0]+'.ape') or skip(o): continue
		N.setdefault(o[0],[]).append((i,o))
	w=open(out,'w'); w.write('grp,name,x0,y0,z0,x1,y1,z1,x2,y2,z2,mR,mG,mB,tag\n'); n=miss=0; un=0
	for k in reversed(N):
		M=mesh(APE+k+'.ape')
		for i,o in reversed(N[k]):
			m=o[2]; X=lambda p:tuple(F(m[c]*p[0]+m[3+c]*p[1]+m[6+c]*p[2]+m[9+c]) for c in range(3)); name=None; rows=[]
			for v,tg in M:
				q=[X(p) for p in v]; h=D.get(rk(q)); r=h[0] if h else None
				if r and not name: name=r[1]
				rows.append((q,r,tg)); miss+=r is None
			name=name or 'obj%d %s'%(1000+i,k); un+=not any(r for _,r,_ in rows)
			for q,r,tg in rows: w.write('%s,%s%s,%s,%s,%s\n'%(r[0] if r else -1,'!' if o[1]&0x10000 else '',name,','.join('%.9g'%x for p in q for x in p),maskof(tg,r),tg)); n+=1
	print('objects',sum(map(len,N.values())),'triangles',n,'(old list',sum(map(len,D.values())),') not in the old list',miss,'objects wholly new',un)
if __name__=='__main__': run(*sys.argv[1:4])
