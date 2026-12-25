# geocmp.py <our .wld> <designers' .wld> [x y z r] : world triangles and placed objects of the two sources against each other, bit by bit (what the bake's rays and samples start from).
import sys,struct,collections
U=struct.unpack_from
def rd(p):
	a=open(p,'rb').read(); nB,nV,nL,nP,nO,nF,nS,nSh=U('<8H',a,32); o=132+nB*176+nL*228; obj=[]
	for i in range(nO):
		n=a[o:o+16].split(b'\0')[0].decode('latin1').lower(); fl=U('<I',a,o+16)[0]; m=U('<12f',a,o+20); us=U('<I',a,o+68)[0]; cd,par=U('<fI',a,o+72); ud=a[o+112:o+112+us]; obj.append((n,fl,m,par,cd,ud)); o+=112+us
	o+=nF*44; 
	for i in range(nSh): us=U('<I',a,o+4+16+48)[0]; o+=88+us
	o+=nV*74792+nP*124; T=[]
	for s in range(nS):
		nm,nv,ni=U('<3I',a,o+20); o+=48; M=[]
		for i in range(nm):
			tx=a[o+4+4:o+4+4+16].split(b'\0')[0].decode('latin1').lower(); q=o+4+4*380; fi,n=U('<2I',a,q); fl=U('<I',a,q+8+128+4)[0]; cf=a[q+8+59]; M.append((tx,fi,n,fl,cf,(a[q+8:q+136],a[o:q]+a[q+136:o+1692]))); o+=1692
		V=[a[o+188*i:o+188*i+72] for i in range(nv)]; o+=nv*188; I=[U('<I',a,o+20*i)[0] for i in range(ni)]; o+=ni*20
		for tx,fi,n,fl,cf,(cm,ly) in M:
			for t in range(fi,fi+n,3): T.append((tx,fl,cf,[V[I[t+k]] for k in range(3)],s,cm[:]+ly))
	assert o==len(a),(o,len(a)); return obj,T
def rd2(p): return rd(p)[1]
if __name__=='__main__':
	(oa,A),(ob,B)=rd(sys.argv[1]),rd(sys.argv[2]); box=list(map(float,[x for x in sys.argv[3:7] if x!="-fl"])); P=lambda v:U('<3f',v,0); print('objects',len(oa),len(ob),'triangles',len(A),len(B))
	near=lambda ps:not box or min(sum((p[k]-box[k])**2 for k in range(3)) for p in ps)<box[3]**2
	k=lambda o:(o[0],)+tuple(round(x,1) for x in o[2][9:]); D=collections.defaultdict(list); [D[k(o)].append(o) for o in oa]; c=collections.Counter(); n=0
	for o in ob:
		h=D.get(k(o)); 
		if not h: c['not in ours']+=1; near([o[2][9:]]) and print('  object not in ours',o[0],[round(x,2) for x in o[2][9:]]); continue
		h=min(h,key=lambda x:sum(abs(p-q) for p,q in zip(x[2],o[2]))); d=max(abs(p-q) for p,q in zip(h[2],o[2])); c['same bits' if h[2]==o[2] else 'off by <1e-5' if d<1e-5 else 'off by <1e-3' if d<1e-3 else 'off more']+=1
		if h[2]!=o[2] and near([o[2][9:]]) and n<12: n+=1; print('  object',o[0],[round(x,3) for x in o[2][9:]],'max diff %.3g'%d,'place same' if h[2][9:]==o[2][9:] else 'place off')
	print(' objects:',dict(c)); G=collections.defaultdict(list); r=lambda v:tuple(round(x*20) for x in P(v))
	for i,t in enumerate(A): G[(t[0],)+tuple(sorted(r(v) for v in t[3]))].append(i)
	c=collections.Counter(); n=0; used=set(); miss=[]
	for t in B:
		h=[i for i in G.get((t[0],)+tuple(sorted(r(v) for v in t[3])),[]) if i not in used]
		if not h: miss.append(t); continue
		best=None
		for i in h:
			for rot in ((0,1,2),(1,2,0),(2,0,1)):
				q=[A[i][3][z] for z in rot]; e=max(abs(x-y) for v,w in zip(q,t[3]) for x,y in zip(U('<6f',v,0),U('<6f',w,0))); 
				if best is None or e<best[0]: best=(e,i,rot,q)
		e,i,rot,q=best; used.add(i); ps=all(v[:12]==w[:12] for v,w in zip(q,t[3])); ns=all(v[12:24]==w[12:24] for v,w in zip(q,t[3])); uv=all(v[40:48]==w[40:48] for v,w in zip(q,t[3])); K=('pos same' if ps else 'POS OFF')+(', normal same' if ns else ', NORMAL OFF')+('' if uv else ', uv off')+('' if rot==(0,1,2) else ', turned')+('' if (t[1],t[2])==(A[i][1],A[i][2]) else ', FLAGS %x,%x'%(t[1]^A[i][1],t[2]^A[i][2])); c[K]+=1
		if (not ps or not ns) and box and near([P(v) for v in t[3]]) and n<20: n+=1; print('  tri',t[0],K,'max %.3g'%e,[[round(x,2) for x in P(v)] for v in t[3]])
	print(' triangles paired:',*['%s %d;'%z for z in c.most_common()]); print(' designers\' not in ours',len(miss),'| ours not in designers\'',len(A)-len(used))
	if box:
		for t in miss:
			if near([P(v) for v in t[3]]): print('  only designers\'',t[0],[[round(x,3) for x in P(v)] for v in t[3]])
		for i,t in enumerate(A):
			if i not in used and near([P(v) for v in t[3]]): print('  only ours',t[0],[[round(x,3) for x in P(v)] for v in t[3]])
	if '-fl' in sys.argv:
		H=collections.defaultdict(list)
		for i,t in enumerate(A): H[tuple(sorted(r(v) for v in t[3]))].append(t)
		for t in B:
			for h in H.get(tuple(sorted(r(v) for v in t[3])),[])[:1]:
				if (t[1]^h[1])&0x60 or t[4-2]!=h[2]: print('  flags',t[0],'designers %x/%x ours %x/%x'%(t[1],t[2],h[1],h[2]),[[round(x,1) for x in P(v)] for v in t[3]])
