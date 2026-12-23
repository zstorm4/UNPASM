# mk.py outdir state.pkl...: write candidate data file, build, lmpack-check; prints per-vol counts
import sys,pickle,subprocess,os; sys.path.insert(0,'tools')
from fsim2 import *; import w08 as w05,fastnb
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d=evaluate(b,b.build(st),(1,2,3,4)); print('fsim',r,sum(r.values()))
o=sys.argv[1]; w05.write(b,st,o+'/store/we08multi08.txt')
subprocess.run('bash tools/bld.sh %s'%o,shell=True)
