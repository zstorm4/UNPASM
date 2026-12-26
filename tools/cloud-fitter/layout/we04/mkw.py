# mkw.py outdir extra_lines state.pkl...: like mk.py, with twins ordered by winding (for "#! orderwind"), every two-sided
# folded material's order rewritten, and extra '#!' lines (';'-separated) inserted after the sha256 line
import sys,pickle,subprocess,os,copy; sys.path.insert(0,'tools')
from fsim2 import *; import w04,fastnb
w04.WIND=True
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
r,d=evaluate(b,b.build(st),tuple(range(1,13))); print('fsim',r,sum(r.values()))
ch={k:v for k,v in st.items() if v is not b.state[k]}
for vm in [(1,'16'),(2,'20'),(3,'21'),(4,'23'),(5,'19'),(6,'16')]:
    s=copy.deepcopy(st[vm]); s['force']=True; ch[vm]=s
o=sys.argv[1]; w04.write(b,ch,o+'/store/we04multi04.txt')
L=open(o+'/store/we04multi04.txt').read().split('\n'); k=[i for i,l in enumerate(L) if l.startswith('#! sha256')][0]+1
L[k:k]=[x for x in sys.argv[2].split(';') if x]; open(o+'/store/we04multi04.txt','w').write('\n'.join(L))
subprocess.run('bash tools/bld.sh %s'%o,shell=True)
