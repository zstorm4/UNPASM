import sys,collections; sys.path.insert(0,'tools')
from fsim2 import *; import w08
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt')
ct={}
for l in open(w08.CT):
    a=l.split(); ct[a[1]]=[tuple(int(c) for c in p.split(',')) for p in a[2].split('|')]
def key(P): return [tuple(round(x*1000) for x in P[3*c:3*c+3]) for c in range(3)]
def near(p,q): return all(abs(p[k]-q[k])<=3 for k in range(3))
res=collections.Counter(); diff=[]
for (v,m),stt in b.state.items():
    if v>2: continue
    toks,tw=w08.twins(b,v,m,b.src)
    for t in stt['F']:
        P=key(b.front[(v,m,t)]['P']); g=ct[tw[t][0]]
        # index of P[c] in g
        ix=[next(k for k in range(3) if near(P[c],g[k])) for c in range(3)]
        same=(ix[1]-ix[0])%3==1
        res[(v,m,same)]+=1
        if not same: diff.append((v,m,t))
for k in sorted(res): print(k,res[k])
import pickle; pickle.dump(diff,open('wind_diff.pkl','wb'))
