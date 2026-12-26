# my/lostk.py base_pkx cand_pkx: list lost keys (material, triangle) of vol 1+
import csv,sys,collections
def load(f):
    c=collections.Counter(); who=collections.defaultdict(list)
    for r in csv.DictReader(open(f)):
        pts=[tuple(round(float(r[q+str(k)]),2) for q in 'xyz') for k in range(3)]
        o=sorted(range(3),key=lambda j:pts[j]); k=(int(r['vol']),tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
        ok=r['mu0']!='' and all(abs(float(r[a])-float(r['m'+a]))<0.6 for a in ('u0','v0','u1','v1','u2','v2'))
        c[k]+=ok; who[k].append((r['material'],r['triangle'],r['back']))
    return c,who
a,wa=load(sys.argv[1]); b,wb=load(sys.argv[2])
for k in a:
    if a[k]>b[k]: print('lost',k[0],wa[k],a[k],'->',b[k])
