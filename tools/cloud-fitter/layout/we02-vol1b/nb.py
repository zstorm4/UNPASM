# my/nb.py state.pkl.. -- labels: per geometric edge, neighbours (by shared corners) in vol 1, with positions, and current E slots
import sys,pickle;sys.path.insert(0,'my')
from ev import *
args=sys.argv[1:]; i=args.index('--'); pk=args[:i]; want=args[i+1:]
e,b,st=load(*pk); T=b.build(st); E=e.allE(T)
idx={lab(T,i):i for i,t in enumerate(T) if t['vol']==1}
def corners(i): return [tuple(round(T[i]['P'][3*c+q],2) for q in range(3)) for c in range(3)]
cor={i:corners(i) for i in idx.values()}
from collections import defaultdict
byc=defaultdict(set)
for i,c in cor.items():
    for p in c: byc[p].add(i)
for w in want:
    i=idx[w]; c=cor[i]; print('==',w,'pos',i,'E',[lab(T,j) if j>=0 else '-' for j in E[i]])
    for ed,(a,bb) in enumerate(((0,1),(1,2),(0,2))):
        nb=[j for j in byc[c[a]]&byc[c[bb]] if j!=i]
        print('  edge',ed,[(lab(T,j),j,'twin' if set(cor[j])==set(c) else '') for j in sorted(nb)])
