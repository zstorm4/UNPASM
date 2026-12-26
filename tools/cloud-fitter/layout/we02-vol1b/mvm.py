# my/mvm.py state.pkl.. -- moves "M:x<M:y" / "M:x>M:y" (same material, fronts) [out=file] [show=a-b]: prints result
import sys,pickle;sys.path.insert(0,'my')
from ev import *
import canon
args=sys.argv[1:]; i=args.index('--'); pk=args[:i]; mv=args[i+1:]
e,b,st=load(*pk); V=int(os.environ.get('VOL','1')); ch_={}; out=None; show=None
for m in mv:
    if m.startswith('out='): out=m[4:]; continue
    if m.startswith('show='): show=tuple(map(int,m[5:].split('-'))); continue
    op='<' if '<' in m else '>'; a,c=m.split(op); M,x=a.split(':'); M2,y=c.split(':'); x=int(x); y=int(y); assert M==M2
    F=list(ch_.get(M,st[(V,M)]['F'])); F.remove(x); q=F.index(y)+(op=='>'); F.insert(q,x); ch_[M]=F
s2=dict(st)
for M,F in ch_.items():
    F=canon.canonF(b,V,M,F); s=dict(st[(V,M)],F=F)
    if s['B'] and not s.get('exp'): s['B']=[(t,0) for t in F]
    s2[(V,M)]=s
T=b.build(s2); ch=charts(e,T,V); at,per=check(e,T,ch,V)
f=next((k for k,p in enumerate(per) if not p[0]),None); print('at',at,'first off',f)
a0,a1=show or (max(0,f-4),f+3)
for k in range(a0,min(len(ch),a1)): print(k,per[k][:3],per[k][3:],' '.join(lab(T,i) for i in ch[k])[:170])
if out: pickle.dump({k:s2[k] for k in ch_ and {(V,M) for M in ch_}},open(out,'wb'))
