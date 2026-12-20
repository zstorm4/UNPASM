import sys
from outG import *
G=[5,10,15,16,17,18]; tf,tb=tgt(G); print([fmt(c) for c in tf],[fmt(c) for c in tb])
mode=sys.argv[1]; good=[]; n=0; t0=time.time(); seen={}
fs=sorted(i for i,x in enumerate(BASEF) if x in G); bs=sorted(i for i,x in enumerate(BASEB) if x in G)
random.seed(1)
def runone(F,B,fm):
    global n
    m,ok=outcome(F,B,fm,G); n+=1
    fr=[c for c in m if all(l[2]=='f' for l in c)]; bk=[c for c in m if all(l[2]=='b' for l in c)]
    k=(tuple(fmt(c) for c in fr),tuple(fmt(c) for c in bk)); seen[k]=seen.get(k,0)+1
    if ok and fr==tf and set(bk)==tb and len(bk)==len(tb): good.append(([x for x in F if x in G],[x for x in B if x in G],fm,[fmt(c) for c in bk])); return True
if mode=='bperm':
    for bp in itertools.permutations(G):
        B=list(BASEB)
        for i,x in zip(bs,bp): B[i]=x
        runone(BASEF,B,{})
elif mode=='rand':
    while time.time()-t0<float(sys.argv[2]):
        fp=random.sample(G,6); bp=random.sample(G,6); F=list(BASEF); B=list(BASEB)
        for i,x in zip(fs,fp): F[i]=x
        for i,x in zip(bs,bp): B[i]=x
        runone(F,B,{x:random.choice((0,3,4)) for x in G})
print('evals',n,'good',len(good))
for k,v in sorted(seen.items(),key=lambda kv:-kv[1])[:15]: print(v,k)
for x in good[:10]: print(x)
pickle.dump(good,open('runs/goodF_%s.pkl'%mode,'wb'))
