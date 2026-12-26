# dupmu.py pkx...: master positions of duplicate-geometry triangles seen across builds (lmpack picks the nearest copy)
import csv,collections,sys,pickle
def key(r):
    pts=[tuple(round(float(r[c+str(k)]),2) for c in 'xyz') for k in range(3)]
    o=sorted(range(3),key=lambda j:pts[j]); return (r['vol'],tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1))),o
pos=collections.defaultdict(set)
for f in sys.argv[1:]:
    for r in csv.DictReader(open(f)):
        if r['mu0']=='': continue
        k,o=key(r)
        pos[k].add(tuple((float(r['mu%d'%j]),float(r['mv%d'%j])) for j in o))
base=collections.Counter(key(r)[0] for r in csv.DictReader(open('base/pkx.csv')))
dk=[k for k,n in base.items() if n>1]
print('dup keys',len(dk),'with >1 master positions seen',sum(1 for k in dk if len(pos[k])>1),'all copies seen',sum(1 for k in dk if len(pos[k])>=base[k]))
pickle.dump({k:pos[k] for k in dk},open('dupmu.pkl','wb'))
