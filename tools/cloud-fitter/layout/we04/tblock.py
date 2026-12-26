# tblock.py vol mat secs out.pkl seed init.pkl: back list rebuilt in retail chart order (blocks), then rotations / in-block
# order / absorbed-back positions searched (fronts and turns kept from init).
import sys,os,pickle,random,time,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
V=int(sys.argv[1]); M=sys.argv[2]; secs=float(sys.argv[3]); out=sys.argv[4]; random.seed(int(sys.argv[5]))
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
loc=Local(b,nb,[(V,M)]); R=loc.R[V]
s0=pickle.load(open(sys.argv[6],'rb'))[(V,M)]; turn=set(s0['form'])
isback=lambda t,sd: (sd=='b')!=(t in turn)
rot=dict(s0['B']); bpos={t:p for p,(t,r) in enumerate(s0['B'])}
blocks=[]; absorbed=[]
for c in R:
    bk=sorted([t for (m,t,sd) in c if isback(t,sd)],key=lambda t:bpos[t]); fr=[t for (m,t,sd) in c if not isback(t,sd)]
    if fr: absorbed+=bk
    else: blocks.append(bk)
def mk(blocks,absorbed,rot):
    B=[t for bl in blocks for t in bl]+absorbed
    return dict(F=list(s0['F']),B=[(t,rot[t]) for t in B],exp=True,form=dict(s0['form']))
def score(s):
    S=dict(b.state); S[(V,M)]=s; (tot,pre),d=loc.score(S); return (pre,tot)
cur=(blocks,absorbed,rot); best=score(mk(*cur)); print('init',best,'blocks',blocks,'absorbed',absorbed,flush=True)
t0=time.time()
while time.time()-t0<secs and best[0]<len(R):
    bl=copy.deepcopy(cur[0]); ab=list(cur[1]); ro=dict(cur[2]); k=random.random()
    if k<0.5:
        for t in random.sample(list(ro),random.choice((1,1,2,3))): ro[t]=random.randrange(3)
    elif k<0.8:
        q=random.randrange(len(bl))
        if len(bl[q])>1: random.shuffle(bl[q])
        if random.random()<0.5:
            t=random.choice(bl[q]); ro[t]=random.randrange(3)
    elif ab:
        i=random.randrange(len(ab)); t=ab.pop(i)
        if random.random()<0.5: ab.insert(random.randrange(len(ab)+1),t)
        else:
            # absorbed back moved into the block list (before block q)
            ab.insert(i,t)
    sc=score(mk(bl,ab,ro))
    if sc>=best:
        if sc>best: print(round(time.time()-t0,1),sc,flush=True)
        cur=(bl,ab,ro); best=sc
print('END',best,'of',len(R))
pickle.dump({(V,M):mk(*cur)},open(out,'wb'))
