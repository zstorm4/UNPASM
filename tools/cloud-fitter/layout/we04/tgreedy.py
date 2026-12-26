# tgreedy.py vol mat out.pkl [init.pkl]: two-sided material built chart by chart in retail order: turns from the prefix rule
# (as tsearch), then for each chart the seed (first member) and the members' rotations (backs; fronts form 0/3/4)
# chosen so that the chart prefix grows. Absorbed backs (in front charts) go at the end of the back list.
import sys,os,pickle,itertools,copy,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
V=int(sys.argv[1]); M=sys.argv[2]; out=sys.argv[3]
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
loc=Local(b,nb,[(V,M)]); R=loc.R[V]
pos={}
for n,c in enumerate(R):
    for (m,t,sd) in c: pos[(t,sd)]=n
pairs=sorted(set(t for (t,sd) in pos))
def faces(t): return pos[(t,'f')],pos[(t,'b')]
k=max(min(faces(t)) for t in pairs)+1
front={}
for t in pairs:
    a,c=faces(t)
    if max(a,c)>=k: front[t]='f' if a<c else 'b'
for n in range(k):
    if any(front.get(t)==sd for (m,t,sd) in R[n]): continue
    for (m,t,sd) in sorted(R[n],key=lambda x:x[1]):
        if t not in front: front[t]=sd; break
for t in pairs:
    if t not in front: front[t]='f'
turn={t for t in pairs if front[t]=='b'}
print('k',k,'turn',sorted(turn),flush=True)
# chart blocks: (n, fronts, backs)
blocks=[]
for n,c in enumerate(R):
    mem=sorted(c,key=lambda x:x[1])
    blocks.append((n,[t for (m,t,sd) in mem if front[t]==sd],[t for (m,t,sd) in mem if front[t]!=sd]))
fo={n:list(f) for n,f,bk in blocks}; bo={n:list(bk) for n,f,bk in blocks}
rot={t:0 for t in pairs}; ff={t:0 for t in pairs}
def state():
    F=[t for n in range(len(R)) for t in fo[n]]
    B=[t for n in range(k,len(R)) for t in bo[n]]+[t for n in range(k) for t in bo[n]]
    form={t:1 for t in turn}
    for t,f in ff.items():
        if f: form[t]={0:1,3:1,4:1}[0] if False else (f if t not in turn else None)
    form={t:v for t,v in form.items() if v}
    return dict(F=F,B=[(t,rot[t]) for t in B],exp=True,form=form)
def score():
    S=dict(b.state); S[(V,M)]=state(); (tot,pre),d=loc.score(S); return (pre,tot)
cur=score(); print('init',cur,flush=True)
for n in range(len(R)):
    if cur[0]>n: continue
    mem=fo[n]+bo[n]; best=None
    # candidates: ordering (seed first) of this chart's list (fronts if front chart else backs), rotations of its backs
    # and of absorbed backs in earlier front charts (these may steal links)
    lst=fo[n] if n<k else bo[n]
    rv=list(dict.fromkeys(fo[n]+bo[n]))[:6]
    for perm in itertools.permutations(lst) if len(lst)<=4 else [tuple(lst)]+[tuple([x]+[y for y in lst if y!=x]) for x in lst]:
        if n<k: fo[n]=list(perm)
        else: bo[n]=list(perm)
        for rs in itertools.product(range(3),repeat=len(rv)):
            for t,r in zip(rv,rs): rot[t]=r
            sc=score()
            if best is None or sc>best[0]: best=(sc,list(perm),dict(rot))
            if sc[0]>n and sc[1]==len(R): break
        if best[0][0]>n and best[0][1]==len(R): break
    sc,perm,r=best
    if n<k: fo[n]=perm
    else: bo[n]=perm
    rot.update(r); cur=score(); print('chart',n,'->',cur,flush=True)
st=state(); print('END',cur,'of',len(R),st)
pickle.dump({(V,M):st},open(out,'wb'))
