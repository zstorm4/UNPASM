# premap.py: base front (vol,mat,tri) -> pre-order triangle index (no-order build), by geometry -> premap.pkl
import csv,pickle,collections
def key(r): return (r['vol'],r['material'],tuple(sorted(tuple(round(float(r[c+str(k)]),3) for c in 'xyz') for k in range(3))))
N=collections.defaultdict(list)
for r in csv.DictReader(open('noord/pkx.csv')):
    if r['back']=='0': N[key(r)].append(int(r['triangle']))
out={}; miss=0
for r in csv.DictReader(open('committed/pkx.csv')):
    if r['back']!='0': continue
    l=N.get(key(r))
    if not l: miss+=1; continue
    out[(int(r['vol']),r['material'],int(r['triangle']))]=l
print('miss',miss,'ambiguous',sum(1 for v in out.values() if len(v)>1))
pickle.dump(out,open('premap.pkl','wb'))
