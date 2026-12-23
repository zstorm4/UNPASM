# cmap.py: map each lmpack (vol,mat) front to retail compiled ids (ct_retail.txt) by geometry -> cmap.pkl
import sys,pickle,collections; sys.path.insert(0,'tools')
from fsim2 import *
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt')
ct=collections.defaultdict(list); geo={}
for l in open('ct_retail.txt'):
    a=l.split(); pts=[tuple(int(c) for c in p.split(',')) for p in a[2].split('|')]; geo[a[1]]=pts
    ct[tuple(sorted(pts))].append(a[1])
def key(P): return tuple(sorted(tuple(round(x*1000) for x in P[3*c:3*c+3]) for c in range(3)))
tally=collections.defaultdict(collections.Counter); miss=0; tw={}
for (v,m,t),f in b.front.items():
    k=key(f['P']); ids=ct.get(k)
    if not ids:
        # tolerance search
        ids=[i for kk,l in ct.items() if all(any(all(abs(p[q]-h[q])<=3 for q in range(3)) for h in kk) for p in k) for i in l]
    if not ids: miss+=1; continue
    tw[(v,m,t)]=ids
    for i in ids: tally[(v,m)]['.'.join(i.split('.')[:2])]+=1
print('miss',miss)
for k in sorted(tally,key=lambda k:(k[0],int(k[1]))): print(k,dict(tally[k]))
pickle.dump((tw,geo),open('cmap.pkl','wb'))
