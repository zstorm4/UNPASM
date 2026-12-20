import os,sys,itertools,collections,math,time; os.environ['PKX']='gbest2/pkx.csv'; sys.path.insert(0,'.')
from rep import *
VOL=2; MAT='24'
line=[l for l in open('gbest2/store/we06multi06.txt').read().split('\n') if l.startswith('#! backs vol02 24 ')][0]
items0=[(int(x.split('.')[0]),int(x.split('.')[1]) if '.' in x else 0) for x in line.split()[4].split(',')]
idx=[i for i,t in enumerate(BASE) if t['vol']==VOL and t['mat']==MAT]
nf=58
fr={BASE[i]['tri']:BASE[i] for i in idx if BASE[i]['tri']<nf}
bslots=[i for i in idx if BASE[i]['tri']>=nf]; bslots.sort(key=lambda i:BASE[i]['tri'])
# retail groups keyed (t,isback)
def k_of(t): return (t['tri'],False) if t['tri']<nf else (t['bt'],True)
for p,i in enumerate(bslots): BASE[i]=dict(BASE[i]); BASE[i]['bt']=items0[p][0]
par={}
def f(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
uvi=collections.defaultdict(list)
for i in idx:
    k=k_of(BASE[i]); par[k]=k; r=BASE[i]['row']
    for c in range(3): uvi[(round(float(r['mu%d'%c]),2),round(float(r['mv%d'%c]),2))].append(k)
for l in uvi.values():
    for t in l[1:]: par[f(t)]=f(l[0])
RG=collections.defaultdict(set)
for k in par: RG[f(k)].add(k)
RS={k:frozenset(s) for s in RG.values() for k in s}
EB=neighbours(BASE)
cell=lambda x: math.floor(x/EPS)
def cells(t): return {(cell(t['P'][3*c]),cell(t['P'][3*c+1]),cell(t['P'][3*c+2])) for c in range(3)}
def nb(cs): return {(a+dx,b+dy,c+dz) for a,b,c in cs for dx in (-1,0,1) for dy in (-1,0,1) for dz in (-1,0,1)}
S=set(idx)
for hop in range(2):
    cs=nb(set().union(*(cells(BASE[i]) for i in S))); S|={i for i,t in enumerate(BASE) if cells(t)&cs}
sub=sorted(S); cs=nb(set().union(*(cells(BASE[i]) for i in idx))); inner={i for i in sub if cells(BASE[i])&cs}
def build(items):
    T2=list(BASE)
    for p,(i,(t,r)) in enumerate(zip(bslots,items)):
        P=fr[t]['P']; V=[P[3:6],P[0:3],P[6:9]]; Q=[x for k in range(3) for x in V[(k+r)%3]]
        T2[i]=dict(vol=VOL,mat=MAT,tri=nf+p,back=False,bt=t,P=Q,N=[-x for x in fr[t]['N']])
    return T2
def evaluate(items):
    T2=build(items); Es=neighbours([T2[i] for i in sub]); E=[list(e) for e in EB]
    for a,i in enumerate(sub):
        if i in inner: E[i]=[sub[j] if j>=0 else -1 for j in Es[a]]
    ch=charts(T2,E,VOL); OS={}; Sx=set(idx)
    for C in ch:
        s=frozenset(k_of(T2[i]) for i in C if i in Sx)
        for k in s: OS[k]=s
    return sum(OS.get(k)==RS[k] for k in RS)
b=evaluate(items0); print('base',b,'of',len(RS),flush=True)
pos={t:p for p,(t,r) in enumerate(items0)}
focus=[29,30,31,32,33,57]
best=b; bi=items0; t0=time.time()
for rots in itertools.product((0,1,2),repeat=len(focus)):
    it=list(items0)
    for t,r in zip(focus,rots): it[pos[t]]=(t,r)
    v=evaluate(it)
    if v>best: best=v; bi=it; print('best',v,rots,flush=True)
print('rot pass',best,round(time.time()-t0))
# then permutations of the focus block positions with best rotations
rot={t:r for t,r in bi}
slots=sorted(pos[t] for t in focus)
for perm in itertools.permutations(focus):
    if time.time()-t0>420: break
    it=list(bi)
    for s,t in zip(slots,perm): it[s]=(t,rot[t])
    v=evaluate(it)
    if v>best: best=v; bi=it; print('best',v,perm,flush=True)
print('FINAL',best,'LINE #! backs vol02 24 '+','.join('%d.%d'%(t,r) if r else '%d'%t for t,r in bi))
