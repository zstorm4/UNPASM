import sys,itertools
from gen import *
vm=(3,'44'); g=Gen([vm]); st0=g.st0
BASEF=[0,1,2,11,3,8,6,9,7,12,13,5,10,15,16,17,18,4,14]
BASEB=[2,0,1,3,8,11,6,7,9,12,13,5,15,17,18,10,16,14,4]
def run(G,revopts):
    G=list(G); out={}
    for rev in revopts:
        for fp in itertools.permutations(G):
            F=[x for x in BASEF if x not in G]
            # place G's F entries: non-rev ones at the group's slots (slot of first G member), rev ones at the end of F
            nr=[x for x in fp if x not in rev]; rv=[x for x in fp if x in rev]
            p=BASEF.index(G[0]) if G[0] in BASEF else 1
            F=F[:p]+nr+F[p:]+rv
            for bp in itertools.permutations(G):
                B=list(BASEB); slots=sorted(B.index(x) for x in G)
                for sl,x in zip(slots,bp): B[sl]=x
                for frs in itertools.product(*[((1,2,5) if x in rev else (0,3,4)) for x in G]):
                    s=copy.deepcopy(st0[vm]); s['F']=F; s['B']=[(x,0) for x in B]; s['form']={x:c for x,c in zip(G,frs) if c}
                    st=dict(st0); st[vm]=s; ch=g.charts(st)[3]
                    mine=tuple(fmt(c) for c in ch if any(l[0]=='44' and l[1] in G for l in c))
                    out.setdefault(mine,(F,B,frs))
    return out
if __name__=='__main__':
    G=[int(x) for x in sys.argv[1].split(',')]; revs=[()]+[tuple(int(y) for y in x.split('+')) for x in sys.argv[2:]]
    o=run(G,revs)
    for k,v in o.items(): print(k,v[2],[x for x in v[0] if x in G],[x for x in v[1] if x in G])
