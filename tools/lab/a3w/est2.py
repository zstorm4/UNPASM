import collections,re
v=collections.defaultdict(set)
for l in open('lists.tsv'):
	a=l.rstrip('\n').split('\t');v[a[0]].add(a[5])
c=collections.Counter();ex={}
for l in open('vfine.tsv'):
	n,s,q,k=l.rstrip('\n').split('\t')
	if v[n]!={'SAME'} or s in('MEM','EXACT'): continue
	ks=sorted(re.sub(r':[+-]?\d+$','',x) for x in re.findall(r'[A-Za-z][^:]*:[+-]?\d+',k)); ks=[x.split('mtl+')[0] or 'mtl' for x in ks]
	t=(s,' '.join(sorted(set(ks))));c[t]+=1;ex.setdefault(t,[]).append(n+' '+(q if s=='SIZE' else ''))
for t,x in c.most_common(45): print(x,t,ex[t][:3])
