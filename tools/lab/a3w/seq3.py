# where the forecast changes: triangles of vol 2 by whole-list order (retail texels as identity), and which chart each belongs to
import csv
def rd(p): return [x for x in csv.DictReader(open(p)) if x['vol']=='2']
a,b=rd('work/c0.csv'),rd('work/c1.csv')
uv=lambda x:tuple(round(float(x[q] or -1),1) for q in('mu0','mv0','mu1','mv1','mu2','mv2'))
import collections
def ch(c):
	d=collections.OrderedDict()
	for x in c: d.setdefault(x['chart'],[]).append((x['material'],int(x['back']),int(x['triangle']),uv(x)))
	return list(d.values())
A,B=ch(a),ch(b);sb={frozenset(t[3] for t in c) for c in B};sa={frozenset(t[3] for t in c) for c in A}
print('charts only before:',[[t[:3] for t in c][:8] for c in A if frozenset(t[3] for t in c) not in sb][:6]);print('only after:',[[t[:3] for t in c][:8] for c in B if frozenset(t[3] for t in c) not in sa][:8])
