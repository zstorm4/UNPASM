# my/why.py state.. -- chartidx lab..: for each lab: dot with the chart seed normal, axis, who points to it, its E
import sys,pickle;sys.path.insert(0,'my')
from ev import *
import rep
args=sys.argv[1:]; i=args.index('--'); pk=args[:i]; k=int(args[i+1]); want=args[i+2:]
e,b,st=load(*pk); T=b.build(st); E=e.allE(T); ch=charts(e,T,1)
idx={lab(T,i):i for i,t in enumerate(T) if t['vol']==1}
sd=ch[k][0]; n0=T[sd]['N']; print('seed',lab(T,sd),'axis',rep.axis(n0))
for w in want:
    j=idx[w]; n=T[j]['N']
    print(w,'pos',j,'dot',round(sum(a*q for a,q in zip(n0,n)),3),'axis',rep.axis(n),'E',[lab(T,x) if x>=0 else '-' for x in E[j]],'pointed by',[lab(T,x) for x in range(len(T)) if j in E[x]])
