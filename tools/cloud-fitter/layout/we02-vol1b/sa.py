# my/sa.py out.pkl seed iters focus(a-b,c,..) [window lo-hi] -- state.pkl..   : hill climb (sideways allowed) on mat 14 order, moves of focus labels
import sys,pickle,random,time;sys.path.insert(0,'my')
from ev import *
import canon
out=sys.argv[1]; seed=int(sys.argv[2]); iters=int(sys.argv[3]); foc=[]
for part in sys.argv[4].split(','):
    a,c=map(int,part.split('-')) if '-' in part else (int(part),int(part)); foc+=list(range(a,c+1))
args=sys.argv[5:]; i=args.index('--'); opt=args[:i]; pk=args[i+1:]
lo,hi=(0,483)
for o in opt:
    if o.startswith('w='): lo,hi=map(int,o[2:].split('-'))
e,b,st=load(*pk); V=int(os.environ.get('VOL','1')); M=os.environ.get('MAT','14'); random.seed(seed)
def score(F):
    s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=F); r,d,T=e.evaluate(s2,[V],strict=False); return (d[V][0] if d[V][0] is not None else 9999,r[V])
F=canon.canonF(b,V,M,list(st[(V,M)]['F'])); cur=score(F); best=cur; bestF=F; print('start',cur,flush=True); t0=time.time()
for n in range(iters):
    G=list(F); k=random.random()
    if k<0.6:
        x=random.choice(foc); G.remove(x)
        if random.random()<0.5: y=random.choice(foc); q=G.index(y)+random.randint(0,1) if y!=x else random.randint(lo,hi-1)
        else: q=random.randint(lo,min(hi,len(G)))
        G.insert(q,x)
    elif k<0.85:
        x,y=random.sample(foc,2); i1,i2=G.index(x),G.index(y); G[i1],G[i2]=G[i2],G[i1]
    else:
        x,y=random.sample(foc,2); G.remove(x); G.remove(y); q=random.randint(lo,min(hi,len(G))); G[q:q]=[x,y]
    G=canon.canonF(b,V,M,G)
    if G==F: continue
    s=score(G)
    if s>=cur:
        F=G; cur=s
        if s>best: best=s; bestF=list(G); print(n,'best',best,round(time.time()-t0),flush=True); pickle.dump({(V,M):dict(st[(V,M)],F=bestF)},open(out,'wb'))
print('done',best)
