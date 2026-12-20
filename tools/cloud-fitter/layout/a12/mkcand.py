# mkcand.py <state.pkl> <dir> : write data file (layout lines only), build, lmpack check (main), est2
import sys,pickle,subprocess,os; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,warnings; warnings.filterwarnings('ignore')
import writer2
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb'))); d=sys.argv[2]
r,_=evaluate(b,b.build(st),(2,3,4)); print('sim',r,sum(r.values())+960)
writer2.write(b,st,d+'/store/we06multi06.txt')
subprocess.run('./bld.sh %s'%d,shell=True)
o=subprocess.run('cd %s && UNPASM_LOCAL=- /home/user/build/lmtools-main/bin/Release/net8.0/lmtools lmpack out/we06multi06.wld -check /home/user/work/retailxbox.mst we06multi06 -out main.csv | grep "^vol"'%d,shell=True,capture_output=True,text=True).stdout
c=[int(l.split(',')[-1].split()[0]) if False else int(l.split('master:')[1].split(',')[2].split()[0]) for l in o.strip().split('\n')]
print('lmpack main',c,sum(c))
print(subprocess.run('python3 est2.py %s'%d,shell=True,capture_output=True,text=True).stdout.strip())
