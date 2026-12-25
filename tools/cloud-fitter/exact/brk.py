# brk.py lights out-dir lamp:dx,dy,dz ... : apply all, list blocks newly wrong / newly right
import sys,os,subprocess
from link import *
L=load(sys.argv[1])
for a in sys.argv[3:]:
    n,d=a.split(':'); d=list(map(float,d.split(',')))
    for l in L:
        if l['name']==n: l['pos']=[x+y for x,y in zip(l['pos'],d)]
save(sys.argv[2],L)
def ml(f): return dict((' '.join(q.split()[:2]),int(q.split()[3])) for q in subprocess.run(['./ml','../scene.bin',f,'../base/'+os.environ.get('W','we08multi08')+'.aid','../ret'],capture_output=True,text=True).stdout.splitlines() if q.startswith('p'))
a,b=ml(sys.argv[1]),ml(sys.argv[2])
print(sum(a.values()),'->',sum(b.values()),'fixed',{k:v for k,v in a.items() if k not in b},'broke',{k:v for k,v in b.items() if v!=a.get(k)})
