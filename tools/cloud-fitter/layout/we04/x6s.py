import sys,pickle,itertools,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
V,M=6,'16'; loc=Local(b,nb,[(V,M)]); R=loc.R[V]
s0=pickle.load(open('ts_v6.pkl','rb'))[(V,M)]; rot=dict(s0['B'])
def score(s):
    S=dict(b.state); S[(V,M)]=s; ch=loc.charts(S)[V]; k=0
    while k<len(ch) and k<len(R) and ch[k]==R[k]: k+=1
    return k,sum(1 for c in ch if c in loc.RS[V])
best=None
Fs=[s0['F']]
# also front orders with 14..17 contiguous in each permutation after 13
base=[t for t in s0['F'] if t not in (14,15,16,17)]
for fp in itertools.permutations((14,15,16,17)):
    F=list(base); i=F.index(13)+1; F[i:i]=list(fp); Fs.append(F)
for F in Fs:
  for bp in itertools.permutations((14,15,16,17)):
    for rs in itertools.product(range(3),repeat=4):
        r=dict(rot); r.update(zip(bp,rs))
        order=[0]+list(bp)+[1,2,3,4,5,6,7,8,9,10,11,12,13,18,19]
        s=dict(F=list(F),B=[(t,r[t]) for t in order],exp=True,form=dict(s0['form']))
        sc=score(s)
        if best is None or sc>best[0]: best=(sc,s); print(sc,F,order,rs,flush=True)
pickle.dump({(V,M):best[1]},open('x6s.pkl','wb'))
