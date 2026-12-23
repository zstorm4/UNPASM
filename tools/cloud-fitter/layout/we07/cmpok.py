# compare at-place triangle sets of two lmtools-sim -out csvs (identity = rotation-invariant corner key)
import csv,sys,collections
def load(p):
    ok={}; 
    for r in csv.DictReader(open(p)):
        c=[tuple(r[k] for k in ('x%d'%q,'y%d'%q,'z%d'%q)) for q in range(3)]
        m=min(range(3),key=lambda q:c[q]); key=tuple(c[(m+q)%3] for q in range(3))
        good=all(abs(float(r['u%d'%q])-float(r['mu%d'%q]))<0.6 and abs(float(r['v%d'%q])-float(r['mv%d'%q]))<0.6 for q in range(3))
        ok[key]=(int(r['vol']),good)
    return ok
A=load(sys.argv[1]); B=load(sys.argv[2])
assert set(A)==set(B)
g=collections.Counter(); l=collections.Counter(); n=collections.Counter()
for k,(v,a) in A.items():
    b=B[k][1]
    if b: n[v]+=1
    if b and not a: g[v]+=1
    if a and not b: l[v]+=1
print('per vol at place:',' '.join('v%d %d'%(v,n[v]) for v in range(7)),'| total',sum(n.values()),'| gained',sum(g.values()),dict(g),'lost',sum(l.values()),dict(l))
