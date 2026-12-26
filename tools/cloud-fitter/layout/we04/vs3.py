# vs3.py secs seed: random search over positions and forms (0/3/4) of vol 1 material 1 slivers, scored by vol 1 prefix
import sys,copy,time,random,pickle; sys.path.insert(0,'tools')
from vsearch import *
random.seed(int(sys.argv[2])); S=[26,27,28,29,30,46,87,88,25,31]
base=b.state[(1,'1')]; cur=copy.deepcopy(base); cur['form']={}
def sc(s):
    st=dict(b.state); st[(1,'1')]=s; return score(st)
best=sc(cur); print('base',best,flush=True); t0=time.time()
while time.time()-t0<float(sys.argv[1]):
    s=copy.deepcopy(cur)
    for _ in range(random.choice((1,1,2,3))):
        t=random.choice(S)
        if random.random()<0.5:
            F=s['F']; F.remove(t); F.insert(random.randrange(len(F)+1),t)
        else:
            f=random.choice((0,3,4))
            if f: s['form'][t]=f
            else: s['form'].pop(t,None)
    r=sc(s)
    if r>=best:
        if r>best: print(round(time.time()-t0),r,s['form'],[x for x in s['F'] if x in S],[s['F'].index(x) for x in S],flush=True)
        best=r; cur=s
pickle.dump({(1,'1'):cur},open('vs3_%s.pkl'%sys.argv[2],'wb')); print('END',best)
