# viol.py <links> <order file>: the certain links an order goes against (items and their places)
import sys
o=[int(l.split()[0]) for l in open(sys.argv[2])]; p={z:i for i,z in enumerate(o)}; V=[tuple(map(int,l.split())) for l in open(sys.argv[1])]; V=[(a,b) for a,b in V if p[a]>p[b]]
print(len(V)); print(' '.join('%d@%d<%d@%d'%(a,p[a],b,p[b]) for a,b in V[:40])); import collections; print(collections.Counter(a for a,b in V).most_common(8),collections.Counter(b for a,b in V).most_common(8))
