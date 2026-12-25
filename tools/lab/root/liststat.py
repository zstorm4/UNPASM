import sys, struct, collections
sys.path.insert(0,'.'); import spare
R=spare.load('sec_ret.tsv'); c=collections.Counter()
for n in sorted(R):
	a=open('ret_raw/%s.ape'%n,'rb').read()
	fo=[o for k,o,b in R[n] if k=='FDX8Mesh_t'][0]
	nib=a[fo+3]; cnto,ibo=struct.unpack_from('<II',a,fo+36)
	ibs=[]
	for i in range(nib):
		cnt=struct.unpack_from('<H',a,cnto+i*2)[0]; p=struct.unpack_from('<I',a,ibo+i*4)[0]
		ibs.append(struct.unpack_from('<%dH'%cnt,a,p) if cnt else ())
	# clusters in file order, per VB the vertices seen so far
	seen=collections.defaultdict(set)
	for o in sorted(set(o for k,o,b in R[n] if k=='cluster')):
		ns=struct.unpack_from('<H',a,o)[0]; vb=a[o+4]; ib=a[o+5]; lt,ls=struct.unpack_from('<HH',a,o+12)
		if ns: 
			# strips: just mark vertices seen
			so=struct.unpack_from('<I',a,o+20)[0]
			for s in range(ns):
				tc=a[so+s*8]; st=struct.unpack_from('<H',a,so+s*8+2)[0]
				seen[vb].update(ibs[ib][st:st+tc+2])
		S=seen[vb]; prevnew=set()
		for t in range(lt):
			f=ibs[ib][ls+t*3:ls+t*3+3]
			new=[v for v in f if v not in S]
			if new:
				c['adds new']+=1
				c['new in corner order' if new==sorted(new) else 'new not in corner order']+=1
			else:
				c['no new: could have come earlier' if not (set(f)&prevnew) else 'no new: right after its last vertex']+=1
			prevnew=set(new) if new else prevnew
			S.update(f)
for k,v in c.most_common(): print(v,k)
