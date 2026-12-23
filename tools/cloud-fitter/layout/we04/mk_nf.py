# mk.py outdir state.pkl...: write candidate data file (w04), build, lmpack-check; prints fsim and lmpack per-vol counts
import sys,pickle,subprocess,os; sys.path.insert(0,'tools')
from fsim2 import *; import w04,fastnb
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d=evaluate(b,b.build(st),tuple(range(1,13))); print('fsim',r,sum(r.values()))
o=sys.argv[1]; ch={k:v for k,v in st.items() if v is not b.state[k]}
w04.write(b,ch,o+'/store/we04multi04.txt')
subprocess.run('bash tools/bld.sh %s'%o,shell=True)
