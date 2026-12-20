import sys
from g44 import *
G=set(int(x) for x in sys.argv[1].split(',')); tgt=target(G); Gl=sorted(G)
best={}
for fg in perms(FG,G):
    for bg in perms(BG,G):
        for frs in itertools.product((0,3,4),repeat=len(Gl)):
            for brs in itertools.product(range(3),repeat=len(Gl)):
                mine,ok=gcharts(mk(fg,bg,dict(zip(Gl,frs)),dict(zip(Gl,brs))),G)
                key=tuple(fmt(c) for c in mine)
                if key not in best: best[key]=(ok,[g for g in fg if set(g)&G],[g for g in bg if set(g)&G],frs,brs)
print('target',[fmt(c) for c in tgt])
for k,v in best.items(): print(k,v[0],v[1:])
