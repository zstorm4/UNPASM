# mk.py outdir state.pkl...: merge states, write the candidate data file (w02), build, lmpack -check; prints sim and lmpack per volume
import sys,os,pickle,subprocess; sys.path.insert(0,'tools')
from eng import *; import w02
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d,_=e.evaluate(st,range(16),strict=False); print('sim',r,sum(r.values()))
o=sys.argv[1]; w02.write(b,st,o+'/store/we02multi02.txt')
pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(o+'/state.pkl','wb'))
subprocess.run('bash tools/bld.sh %s'%o,shell=True)
