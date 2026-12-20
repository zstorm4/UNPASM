import sys,copy; sys.path.insert(0,'tools')
from fsim2 import *
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt')
r,d=evaluate(b,b.build(b.state),(1,2,3,4)); print('base',r)
st=dict(b.state); s=copy.deepcopy(st[(3,'43')]); s['form']={28:1}; st[(3,'43')]=s
r,d=evaluate(b,b.build(st),(1,2,3,4)); print('turn28',r)
