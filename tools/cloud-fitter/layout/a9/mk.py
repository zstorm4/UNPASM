# mk.py <outdir> <pkl>...   merge states, write data file, run lmpack and est
import sys,pickle,subprocess; sys.path.insert(0,'tools')
from fsim import *; from writer import write
b=Base('base/pkx.csv','base/store/we06multi06.txt')
st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
T=b.build(st); r,d=evaluate(b,T,(2,3,4)); print('sim',r)
write(b,st,sys.argv[1]+'/store/we06multi06.txt')
print('lmpack',subprocess.run(['./pk.sh',sys.argv[1]],capture_output=True,text=True).stdout.strip())
print(subprocess.run(['python3','est.py',sys.argv[1]],capture_output=True,text=True).stdout.strip())
