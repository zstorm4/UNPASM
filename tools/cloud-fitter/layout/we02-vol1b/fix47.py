# fix47.py out.pkl: vol 1 material 4: charts 47-51 in the order whose skyline equals retail's (big {4:125,130-134,12,28} first, seed 4:130)
import sys,pickle; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state); F=list(st[(1,'4')]['F']); i=F.index(124)
m=[130,125,131,132,133,134,141,142,143,144,145,124,126,127,128,129]
new=dict(st[(1,'4')],F=F[:i]+m+[x for x in F[i:] if x not in m])
pickle.dump({(1,'4'):new},open(sys.argv[1],'wb'))
s2=dict(st); s2[(1,'4')]=new; r,d,T=e.evaluate(s2,[1]); print(r,d[1][0])
