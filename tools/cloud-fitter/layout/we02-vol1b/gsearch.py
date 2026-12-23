# gsearch.py vol mat ids secs seed out.pkl init.pkl...: random search over front positions (within the material) and
# corner rotations (forms 3/4) of the given fronts; score = vol chart prefix vs retail (then sets), local evaluator.
import sys,copy,time,random,pickle
V,M,S,secs,seed,out=sys.argv[1],sys.argv[2],sys.argv[3],float(sys.argv[4]),int(sys.argv[5]),sys.argv[6]
sys.argv=[sys.argv[0],V,M,S,'0']+sys.argv[7:]
sys.path.insert(0,'tools'); import osearch as O
V=int(V); S=[int(x) for x in S.split(',')]; random.seed(seed)
cur=copy.deepcopy(O.st0[(V,M)]); cur.setdefault('form',{})
def sc(s):
    st=dict(O.st0); st[(V,M)]=s; return O.score(st)
best=sc(cur); print('base',best,flush=True); t0=time.time()
while time.time()-t0<secs:
    s=copy.deepcopy(cur)
    for _ in range(random.choice((1,1,2,3))):
        t=random.choice(S)
        if random.random()<0.6:
            F=s['F']; i=F.index(t); F.remove(t); F.insert(max(0,min(len(F),i+random.randint(-12,12))),t)
        else:
            f=random.choice((0,3,4))
            if f: s['form'][t]=f
            else: s['form'].pop(t,None)
    r=sc(s)
    if r>=best:
        if r>best: print(round(time.time()-t0),r,{k:v for k,v in s['form'].items() if k in S},flush=True)
        best=r; cur=s
pickle.dump({(V,M):cur},open(out,'wb')); print('END',best)
