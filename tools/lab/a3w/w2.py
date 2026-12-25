# W2: do retail's cut vertices carry a parent corner's basis?  retail data only
import sys,glob,os,collections,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work')
import wm
tot=collections.Counter();per={}
for p in sorted(sum((glob.glob('ret/'+w+'*.ape') for w in sys.argv[1:]),[])):
	m=wm.load(p);n=os.path.basename(p)[:-4]
	if not any(v['bas'] for v in m.vbs): continue
	tot['meshes with basis']+=1
	c=collections.Counter()
	for vi,v in enumerate(m.vbs):
		if not v['bas']: continue
		B=[m.a[v['bas']+24*i:v['bas']+24*i+24] for i in range(v['n'])]
		N=collections.defaultdict(set)
		for i in range(v['n']):
			o=v['o']+i*v['st'];N[B[i]].add((m.a[o:o+12],m.a[o+12:o+24]))
		# T.N==0 up to rounding in an uncut corner; a carried basis need not be square to the vertex's own (lerped) normal
		c['verts']+=v['n']
		used=set()
		for x in m.mats:
			for k in x.cl:
				if k.vb!=vi: continue
				for t in wm.tris(m,k):
					used.update(t)
					q=[B[i] for i in t]
					c['tris']+=1
					if len(set(q))==3: c['tris 3 different']+=1
					elif len(set(q))==1: c['tris 1 basis']+=1
		c['verts used']+=len(used)
		c['basis shared with another place']+=sum(1 for i in used if len({a for a,b in N[B[i]]})>1)
	per[n]=c;tot.update(c)
print(dict(tot))
for n in('wewrresrch4_v002','wemccity_03_v001'): print(n,dict(per.get(n,{})))
w=collections.Counter()
for n in per: w[n[:-5]]+=1
print(len(w),w.most_common(30))
