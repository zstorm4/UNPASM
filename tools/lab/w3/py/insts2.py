# insts2.py <in folder> <world> <sibling .wld> <out folder> <kind>...: as insts.py, by texture coordinates alone (objects stretched as well as moved): copies found among themselves first, each class against the sibling's objects
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from uvmap import *; import tie,shutil,io,contextlib
d,w,sf,out=sys.argv[1:5]; P=load(sf); f=bytearray(open(d+'/'+w+'.wld','rb').read()); S=wldsrc.load(d+'/'+w+'.wld')[0]
for k in map(int,sys.argv[5:]):
	t=S.mats[k]; tex=t.raw[8:24].split(b'\0')[0].lower().decode(); T,U,cls=tie.classes(d+'/'+w+'.wld',k); B=[]
	for r,ms in cls:
		R=[]
		for key,part in P.items():
			if key[2]==tex and len(r)*.5<=len(part)<=250: b=fit(U,r,part); R.append((b[0],-len(part),key,b[2],b[1]))
		R.sort(key=lambda q:(-q[0],-q[1],q[2])); b=R[0] if R else (0,)
		if b[0]<len(r): print('   kind',k,'group',len(r),'x',len(ms)+1,'best',[(q[0],q[2],-q[1]) for q in R[:2]])
		for m in [{a:a for a in r}]+ms:
			O={q[2]:{m[a]:q[3][a] for a in r} for q in R if q[0]==len(r) and all(v[1]==0 for v in q[3].values())} or {q[2]:{m[a]:q[3][a] for a in r} for q in R if q[0]==len(r)}
			B.append([O,sorted(m.values())])
	box=lambda m:([min(p[c] for z in m for p in T[z]) for c in range(3)],[max(p[c] for z in m for p in T[z]) for c in range(3)])
	# (groups of one object's material that lie together and fill each other's gaps are one instance)
	for b in B: b.append(box(b[1]))
	size={key:len(p) for key,p in P.items()}
	while True:
		best=None
		for i in range(len(B)):
			for j in range(i):
				ce=math.dist([sum(q[x] for q in B[i][2])/2 for x in range(3)],[sum(q[x] for q in B[j][2])/2 for x in range(3)])
				if ce>40: continue
				for key in B[i][0]:
					if key not in B[j][0]: continue
					a={v[0] for v in B[i][0][key].values()}; c={v[0] for v in B[j][0][key].values()}
					if a&c: continue
					e=(ce+(0 if len(a)+len(c)==size[key] else 6),i,j,key)
					if best is None or e<best: best=e
		if not best: break
		_,i,j,key=best; O={}
		for q in B[i][0]:
			if q in B[j][0] and not {v[0] for v in B[i][0][q].values()}&{v[0] for v in B[j][0][q].values()}: O[q]={**B[i][0][q],**B[j][0][q]}
		B[j]=[O,B[i][1]+B[j][1],None]; B[j][2]=box(B[j][1]); del B[i]
	B.sort(key=lambda b:sum(b[1])/len(b[1])); new=[]
	for b in B:
		key=min(b[0],key=lambda q:(size[q]!=len(b[1]),q)) if b[0] else None; m=b[0].get(key); b[0]=key
		new+=[(z,m[z][1]) for z in sorted(b[1],key=lambda z:m[z][0])] if m else [(z,0) for z in sorted(b[1])]
	print('kind',k,tex,len(T),'instances',[(b[0][:2] if b[0] else '-',len(b[1])) for b in B],'begun elsewhere',sum(1 for z,r in new if r)); base=S.voff+188*S.nv
	for n,(z,r) in enumerate(new):
		ix=S.ix[t.first+3*z:t.first+3*z+3]; r=(3-r)%3; ix=ix[r:]+ix[:r]
		for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*n+c),ix[c])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out)
