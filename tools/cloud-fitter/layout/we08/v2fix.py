import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); fastnb.install(b)
s=copy.deepcopy(b.state[(2,'20')]); F=s['F']
for t,after in ((1186,715),(1187,987)):
    F.remove(t); F.insert(F.index(after)+1,t)
st=dict(b.state); st[(2,'20')]=s
r,d=evaluate(b,b.build(st),(1,2,3,4)); print(r,sum(r.values()),d[2][0])
pickle.dump({(2,'20'):s},open('v2fix.pkl','wb'))
