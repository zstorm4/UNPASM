# apemap.py: guess apetris triangle index (pre-order decompiled) for each two-sided front: rank of the pair by its first compiled twin
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt')
tw,geo=pickle.load(open('cmap.pkl','rb'))
def k(i): return tuple(int(x) for x in i.split('.'))
out={}
for (v,m) in [(1,'16'),(2,'20'),(3,'21'),(4,'23'),(5,'19'),(6,'16')]:
    pre='%d.%d.'%(v-1,int(m)-1); F=b.state[(v,m)]['F']
    firsts={t:min((x for x in tw[(v,m,t)] if x.startswith(pre)),key=k) for t in F}
    rank=sorted(F,key=lambda t:k(firsts[t]))
    out[(v,m)]={t:n for n,t in enumerate(rank)}   # F id -> apetris index
    print(v,m,'apetris idx -> F id:',rank, [firsts[t] for t in rank][:4])
pickle.dump(out,open('apemap.pkl','wb'))
