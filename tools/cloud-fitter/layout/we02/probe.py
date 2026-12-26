# probe.py n: n builds with shuffled/reversed orders of the duplicate-holding materials -> probes/pN/pkx.csv (lmpack nearest copies)
import sys,os,pickle,random,copy,subprocess,csv,collections; sys.path.insert(0,'tools')
from eng import *; import w02
e=Eng(); b=e.b
dm=set()
cnt=collections.Counter()
for t in b.T:
    k=(t['vol'],tuple(sorted(tuple(round(x,2) for x in t['P'][3*c:3*c+3]) for c in range(3))))
    cnt[k]+=1
for t in b.T:
    k=(t['vol'],tuple(sorted(tuple(round(x,2) for x in t['P'][3*c:3*c+3]) for c in range(3))))
    if cnt[k]>1: dm.add((t['vol'],t['mat']))
print('materials with dups',sorted(dm))
for n in range(int(sys.argv[1]),int(sys.argv[2])):
    random.seed(n); st=dict(b.state)
    for vm in dm:
        s=copy.deepcopy(st[vm]); F=list(s['F'])
        if n%3==0: F=F[::-1]
        elif n%3==1: random.shuffle(F)
        else:
            k=random.randrange(len(F)); F=F[k:]+F[:k]
        s['F']=F
        if s['B'] and not s.get('exp'): s['B']=[(t,0) for t in F]
        st[vm]=s
    o='probes/p%d'%n; w02.write(b,st,o+'/store/we02multi02.txt',log=lambda *a:None)
    subprocess.run('bash tools/bld.sh %s >/dev/null; W=$(find %s/out -name we02multi02.wld); UNPASM_LOCAL=- /home/user/build/lmtools-pk/bin/Release/net8.0/lmtools lmpack $W -check /home/user/work/retailxbox.mst we02multi02 -out %s/pkx.csv > /dev/null 2>&1; rm -rf %s/out'%(o,o,o,o),shell=True)
    print('probe',n,flush=True)
