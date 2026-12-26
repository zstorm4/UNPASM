# mk.py outdir state.pkl...: write candidate data file, build, lmpack-check; prints fsim and lmpack per-vol counts
import sys,pickle,subprocess,os; sys.path.insert(0,'tools')
from fsim2 import *; import w01,fastnb
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d=evaluate(b,b.build(st),tuple(sorted(PAGE))); print('fsim',sum(r.values()),{v:r[v] for v in r if r[v]!=b.base_r.get(v)} if hasattr(b,'base_r') else r)
o=sys.argv[1]; w01.write(b,st,o+'/store/we01multi01.txt')
subprocess.run('bash tools/bld.sh %s'%o,shell=True)
