# my/mv.py base.pkl... -- moves: "x<y" (move x right before y) / "x>y" (right after y); prints charts 343-366
import sys,pickle;sys.path.insert(0,'my')
from ev import *
import canon
args=sys.argv[1:]; i=args.index('--'); pk=args[:i]; mv=args[i+1:]
e,b,st=load(*pk); V=1; M='14'
F=list(st[(V,M)]['F'])
for m in mv:
    if m.startswith('out='): continue
    op='<' if '<' in m else '>'; x,y=map(int,m.split(op)); F.remove(x); q=F.index(y)+(op=='>'); F.insert(q,x)
F=canon.canonF(b,V,M,F); s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=F)
T=b.build(s2); ch=charts(e,T,1); at,per=check(e,T,ch,1)
f=next(k for k,p in enumerate(per) if not p[0]); print('at',at,'first off',f)
for k in range(343,min(len(ch),f+3)): print(k,per[k][:3],per[k][3:],' '.join(lab(T,i) for i in ch[k])[:170])
for m in mv:
    if m.startswith('out='): pickle.dump({(V,M):s2[(V,M)]},open(m[4:],'wb'))
