# lists.py [world...] : list-level comparison of live against retail. lists_k02.tsv: volume mat cluster ret-key status
import sys,glob,os,collections

sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)) if '__file__' in globals() else '.')
import wm
W=sys.argv[1:]
out=open('lists_k02.tsv','w');T=collections.defaultdict(collections.Counter);V=collections.Counter()
for p in sorted(glob.glob('k02v/*.ape')):
	n=os.path.basename(p)[:-4]
	if W and n[:-5] not in W: continue
	r=wm.load('ret/'+os.path.basename(p));l=wm.load('k02v/%s.ape'%n);w=n[:-5]
	ks=lambda m:[(x.shader,x.layers,x.cl and len(x.cl)) for x in m.mats]
	kr,kl=ks(r),ks(l)
	ms='mats_same' if kr==kl else ('mats_perm' if sorted(kr)==sorted(kl) else 'mats_diff')
	V[ms]+=1
	# match materials: by key, k-th occurrence, best by triangle-key overlap
	fr=[];
	def cl(m):
		z=[]
		for i,x in enumerate(m.mats):
			for j,c in enumerate(x.cl):
				t=wm.tris(m,c); kk=[tuple(wm.vkey(m,c.vb,q) for q in a) for a in t]
				rot=lambda a:min(a,a[1:]+a[:1],a[2:]+a[:2])
				z.append(dict(i=i,j=j,k=(x.shader,x.layers),c=c,exact=kk,win=collections.Counter(rot(a) for a in kk),pos=collections.Counter(tuple(sorted(b[:12] for b in a)) for a in kk),seq=[(s[0],[wm.vkey(m,c.vb,q) for q in s[1]]) for s in wm.seqs(m,c)],raw=[s for s in wm.seqs(m,c)],nt=len(t)))
		return z
	zr,zl=cl(r),cl(l);idx=collections.defaultdict(set)
	for q,z in enumerate(zl):
		for a in z['pos']: idx[a].add(q)
	used=set()
	for z in zr:
		cnt=collections.Counter(q for a in z['pos'] for q in idx.get(a,()) if q not in used and zl[q]['k']==z['k'] and zl[q]['c'].flags==z['c'].flags)
		if not cnt: st='nomatch';o=None
		else:
			q=max(cnt,key=lambda q:(cnt[q],-abs(zl[q]['nt']-z['nt'])));used.add(q);o=zl[q]
			if o['seq']==z['seq']: st='SAME' if (o['i'],o['j'])==(z['i'],z['j']) and o['raw']==z['raw'] else 'same_seq_other_idx'
			elif o['win']==z['win']: st='order'
			elif o['pos']==z['pos']: st='winding'
			elif sum(o['pos'].values())==sum(z['pos'].values()): st='tris_moved'
			else: st='tris_diff'
		T[w][st]+=1
		out.write('%s\t%d.%d\t%s\t%s\t%d\t%s\t%s\n'%(n,z['i'],z['j'],z['k'][0][2],z['k'][1],z['nt'],st,'' if not o else '%d.%d %d'%(o['i'],o['j'],o['nt'])))
out.close();tt=collections.Counter()
for w in sorted(T): print(w,dict(T[w]));tt+=T[w]
print(tt);print(V)
