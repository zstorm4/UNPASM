# rot.py: per front, the corner permutation from our built corner order to retail's compiled corner order
import sys,pickle,collections; sys.path.insert(0,'tools')
from fsim2 import *
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt')
tw,geo=pickle.load(open('cmap.pkl','rb'))
cnt=collections.Counter(); diff={}
for (v,m,t),f in b.front.items():
    pts=[tuple(round(x*1000) for x in f['P'][3*c:3*c+3]) for c in range(3)]
    pre='%d.%d.'%(v-1,int(m)-1)
    res=[]
    for i in tw[(v,m,t)]:
        if not i.startswith(pre): continue
        g=geo[i]
        perm=tuple(min(range(3),key=lambda k:sum(abs(p[q]-g[k][q]) for q in range(3))) for p in pts)
        res.append((i,perm))
    perms=set(p for i,p in res)
    cnt[(v,tuple(sorted(perms)))]+=1
    if (0,1,2) not in perms: diff[(v,m,t)]=res
for k in sorted(cnt): print(k,cnt[k])
pickle.dump(diff,open('rotdiff.pkl','wb')); print(len(diff))
