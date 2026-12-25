import sys,collections
def L(p):
	d=collections.Counter(); 
	for l in open(p).read().split('\n')[1:]:
		f=l.split(',')
		if len(f)<11: continue
		v=list(map(float,f[2:11])); d[(f[1].lstrip('!'),tuple(sorted(tuple(round(x*20) for x in v[i:i+3]) for i in (0,3,6))))]+=1
	return d
a,b=L(sys.argv[1]),L(sys.argv[2]); c=collections.Counter(); e=collections.Counter()
for k,v in (a-b).items(): c[k[0].split(' ')[1]]+=v
for k,v in (b-a).items(): e[k[0].split(' ')[1]]+=v
print('only first',c.most_common(12)); print('only second',e.most_common(12)); m=collections.Counter(v for v in a.values()); n=collections.Counter(v for v in b.values()); print('multiplicity',m,n)
