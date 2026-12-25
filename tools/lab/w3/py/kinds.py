# kinds.py <whole .wld> <kindcharts file> <out .wld> [a<b ...]: the kinds put in an order the charts allow, moved as little as may be
import sys,struct,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,c,out=sys.argv[1:4]; s=wldsrc.load(a)[0]; N=len(s.mats); f=bytearray(open(a,'rb').read()); Aft=collections.defaultdict(set); why=collections.defaultdict(list)
for l in open(c):
	v,x,y,n,m=map(int,l.split()); Aft[y].add(x); why[(x,y)].append((v,n,m))
for z in sys.argv[4:]: x,y=map(int,z.split('<')); Aft[y].add(x)
nm=lambda k:'%d %s'%(k,s.mats[k].raw[8:24].split(b'\0')[0].decode()); both=[(x,y) for y in Aft for x in Aft[y] if x<y and x in Aft and y in Aft[x]]
for x,y in both: print('both ways:',nm(x),'|',nm(y),why[(x,y)],why[(y,x)])
for y in sorted(Aft):
	for x in sorted(Aft[y]):
		if x>y: print(nm(x),'before',nm(y),why[(x,y)][:4])
left=list(range(N)); new=[]
while left:
	k=next((k for k in left if not (Aft[k]&set(left)-{k})),None)
	if k is None: k=left[0]; print('circle at',nm(k))
	left.remove(k); new.append(k)
print('order',new if new!=list(range(N)) else 'as it is'); recs=[bytes(f[t.off:t.off+1692]) for t in s.mats]
for p,k in enumerate(new): f[s.mats[p].off:s.mats[p].off+1692]=recs[k]
open(out,'wb').write(f)
