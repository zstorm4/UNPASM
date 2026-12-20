import sys,copy,pickle; sys.path.insert(0,'tools')
from fsim2 import *; from estsim import Est
import fastnb, warnings; warnings.filterwarnings('ignore')
from movelib import moves
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b); es=Est(b)
st=dict(b.state); res=[]
for vm in [(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]:
    for t in b.state[vm]['F']:
        for mv,s in moves(st,vm,t):
            st2=dict(st); st2[vm]=s; fl={}; r,d=evaluate(b,b.build(st2),(2,3,4),fl)
            if min(r.values())<0: continue
            res.append((sum(r.values()),-es.score(fl),mv,r,{vm:s}))
res.sort(key=lambda x:(x[0],x[1]),reverse=True)
for x in res[:12]: print(x[0],round(-x[1],4),x[2],x[3])
pickle.dump(res[:20],open(sys.argv[2],'wb'))
