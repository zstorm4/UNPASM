import sys,collections; import geocmp as g
O='D:/unpasm-source/Original_Sources/'
for w in sys.argv[1:]:
	a,_=g.rd(O+'PASM/PasmFolders/Local/%s.wld'%w); b,_=g.rd(O+'worlds/%s.wld'%w); c=collections.Counter(); used=set()
	k=lambda x:(x[0],)+tuple(round(v,1) for v in x[2][9:]); D=collections.defaultdict(list); [D[k(x)].append(i) for i,x in enumerate(a)]; same=[x[0] for x in a]==[x[0] for x in b]
	for y in b:
		h=D.get(k(y))
		if not h: c[('MISSING',y[0])]+=1; continue
		x=a[h.pop(0)]
		if x[1]!=y[1]: c[(y[0],'designers %x ours %x'%(y[1],x[1]))]+=1
	print(w,'objects',len(a),len(b),'same order' if same else 'OTHER ORDER',dict(c))
