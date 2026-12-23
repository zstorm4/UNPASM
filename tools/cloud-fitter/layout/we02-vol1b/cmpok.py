# cmpok.py base_pkx cand_pkx: per volume, triangles at retail's texels gained / lost (identity = corners + side; duplicates by count)
import csv,sys,collections
def load(f):
    c=collections.Counter(); tot=collections.Counter()
    for r in csv.DictReader(open(f)):
        pts=[tuple(round(float(r[q+str(k)]),2) for q in 'xyz') for k in range(3)]
        o=sorted(range(3),key=lambda j:pts[j]); k=(int(r['vol']),tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
        ok=r['mu0']!='' and all(abs(float(r[a])-float(r['m'+a]))<0.6 for a in ('u0','v0','u1','v1','u2','v2'))
        c[k]+=ok; tot[k[0]]+=ok
    return c,tot
a,ta=load(sys.argv[1]); b,tb=load(sys.argv[2])
for v in sorted(set(ta)|set(tb)):
    g=sum(max(0,b[k]-a[k]) for k in set(a)|set(b) if k[0]==v); l=sum(max(0,a[k]-b[k]) for k in set(a)|set(b) if k[0]==v)
    if g or l: print('vol %2d: %4d -> %4d  gained %4d lost %3d'%(v,ta[v],tb[v],g,l))
print('total',sum(ta.values()),'->',sum(tb.values()))
