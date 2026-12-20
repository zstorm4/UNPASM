import sys,itertools,random,collections,math,json; sys.path.insert(0,'.')
from rep import *
vol=int(sys.argv[1]); mat=sys.argv[2]; budget=float(sys.argv[3]); seed=int(sys.argv[4]) if len(sys.argv)>4 else 1
random.seed(seed)
EB=neighbours(BASE)
idx=[i for i,t in enumerate(BASE) if t['vol']==vol and t['mat']==mat]
cell=lambda x: math.floor(x/EPS)
def cells(t): return {(cell(t['P'][3*c]),cell(t['P'][3*c+1]),cell(t['P'][3*c+2])) for c in range(3)}
def nb(cs): return {(a+dx,b+dy,c+dz) for a,b,c in cs for dx in (-1,0,1) for dy in (-1,0,1) for dz in (-1,0,1)}
S=set(idx)
for hop in range(2):
    cs=nb(set().union(*(cells(BASE[i]) for i in S)))
    S|={i for i,t in enumerate(BASE) if cells(t)&cs}
sub=sorted(S); inner=set(idx)
cs=nb(set().union(*(cells(BASE[i]) for i in idx))); inner|={i for i in sub if cells(BASE[i])&cs}
# retail groups within material
def key(t): return (t['tri'],t['back'])
rows=[BASE[i]['row'] for i in idx]
par={}
def f(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for r in rows: par[(int(r['triangle']),r['back']!='0')]=(int(r['triangle']),r['back']!='0')
uvi=collections.defaultdict(list)
for r in rows:
    for k in range(3): uvi[(round(float(r['mu%d'%k]),1),round(float(r['mv%d'%k]),1))].append((int(r['triangle']),r['back']!='0'))
for l in uvi.values():
    for t in l[1:]: par[f(t)]=f(l[0])
RG=collections.defaultdict(set)
for k in par: RG[f(k)].add(k)
RS={k:frozenset(s) for s in RG.values() for k in s}
nb_=sum(1 for i in idx if BASE[i]['back']); fronts=sorted(BASE[i]['tri'] for i in idx if not BASE[i]['back'])
def evaluate(items):
    T2=with_backs(BASE,vol,mat,items)
    Es=neighbours([T2[i] for i in sub])
    E=[list(e) for e in EB]
    for a,i in enumerate(sub):
        if i in inner: E[i]=[sub[j] if j>=0 else -1 for j in Es[a]]
    ch=charts(T2,E,vol)
    OS={}
    for C in ch:
        s=frozenset(key(T2[i]) for i in C if i in set(idx))
        for k in s: OS[k]=s
    return sum(OS.get(k)==RS[k] for k in RS), len(RS)
base=[(t,0) for t in fronts]
b=evaluate(base); print('base',b,flush=True)
best=b[0]; cur=base; curv=b[0]; bestitems=base
import time; t0=time.time(); T=1.0; it=0
exh = nb_<=4
if exh:
    for perm in itertools.permutations(fronts):
        for rots in itertools.product((0,1,2),repeat=nb_):
            items=list(zip(perm,rots)); v=evaluate(items)[0]
            if v>best: best=v; bestitems=items; print('best',v,items,flush=True)
else:
    while time.time()-t0<budget:
        it+=1; items=list(cur)
        if random.random()<0.5:
            k=random.randrange(nb_); items[k]=(items[k][0],random.choice([r for r in (0,1,2) if r!=items[k][1]]))
        else:
            a=random.randrange(nb_); c=min(nb_-1,max(0,a+random.randint(-4,4))); items[a],items[c]=items[c],items[a]
        v=evaluate(items)[0]
        T=max(0.05,1.0*(1-(time.time()-t0)/budget))
        if v>=curv or random.random()<math.exp((v-curv)/T):
            cur=items; curv=v
            if v>best: best=v; bestitems=items; print('best',v,'it',it,flush=True)
print('FINAL',best,'of',len(RS),'base',b[0])
print('LINE #! backs vol%02d %s %s'%(vol,mat,','.join('%d.%d'%(t,r) if r else '%d'%t for t,r in bestitems)))
