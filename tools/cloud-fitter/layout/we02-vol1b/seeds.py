# my/seeds.py state.. -- lab..: which members can seed a chart holding all (dot>0.9, same axis)
import sys,pickle;sys.path.insert(0,'my')
from ev import *
import rep
args=sys.argv[1:]; i=args.index('--'); pk=args[:i]; want=args[i+1:]
e,b,st=load(*pk); T=b.build(st)
idx={lab(T,i):i for i,t in enumerate(T) if t['vol']==1}
for s in want:
    n0=T[idx[s]]['N']; bad=[(w,round(sum(a*q for a,q in zip(n0,T[idx[w]]['N'])),3)) for w in want if not (sum(a*q for a,q in zip(n0,T[idx[w]]['N']))>0.9 and rep.axis(T[idx[w]]['N'])==rep.axis(n0))]
    print(s,'OK' if not bad else bad[:4])
