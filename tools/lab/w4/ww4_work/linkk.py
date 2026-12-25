# parents whose pieces lie in materials of different recovered flags: linked groups of vol.mat
import sys,struct,collections,subprocess
w=sys.argv[1]; g={}
def f(x):
	while g.setdefault(x,x)!=x: x=g[x]
	return x
for l in open('../w5/par_mp3/%s.tsv'%w):
	p=[tuple(map(int,q.split('.')[:2])) for q in l.rstrip().split('\t')[1].split()]
	for q in p[1:]: g[f(q)]=f(p[0])
clear=[tuple(map(int,l.split()[2][3:].split(':'))) for l in open('data/%s.txt'%w) if l.startswith('#! clear') or l.startswith('#! noblock')]
C=collections.defaultdict(set)
for x in list(g): C[f(x)].add(x)
for s in C.values():
	h=[c for c in clear if c in s]
	if h: print(w,'clear',h,'linked with',sorted(s-set(h)))
for c in clear:
	if c not in g: print(w,'clear',c,'in no parent')
