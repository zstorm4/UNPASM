# reach.py <folder> <kind> <links> <n> : for each of the kind's first n items: how many must stand before it, and whether it may be the first
import sys,collections; d,k,f,n=sys.argv[1:5]; n=int(n); B=collections.defaultdict(set)
for l in open(f): a,b=map(int,l.split()); B[b].add(a)
def anc(z):
	s=set(); q=[z]
	while q:
		x=q.pop()
		for y in B[x]:
			if y not in s: s.add(y); q.append(y)
	return s
print(' '.join('%d:%d'%(z,len(anc(z))) for z in range(n)))
