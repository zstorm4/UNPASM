import sys,itertools,random
from gen import *
vm=(3,'44'); g=Gen([vm]); st0=g.st0
BASEF=[0,1,2,11,3,8,6,9,7,12,13,5,10,15,16,17,18,4,14]
BASEB=[2,0,1,3,8,11,6,7,9,12,13,5,15,17,18,10,16,14,4]
R44=[c for c in RET[3] if any(l[0]=='44' for l in c)]
def tgt(G):
    T=[c for c in R44 if any(l[1] in G for l in c)]
    return [c for c in T if all(l[2]=='f' for l in c)],set(c for c in T if all(l[2]=='b' for l in c))
def configs(G,rev=(),forms=None,fperm=True,bperm=True):
    fs=sorted(i for i,x in enumerate(BASEF) if x in G); bs=sorted(i for i,x in enumerate(BASEB) if x in G)
    for fp in (itertools.permutations(G) if fperm else [tuple(BASEF[i] for i in fs)]):
        F=list(BASEF)
        for i,x in zip(fs,fp): F[i]=x
        F=[x for x in F if x not in rev]+[x for x in fp if x in rev]
        for bp in (itertools.permutations(G) if bperm else [tuple(BASEB[i] for i in bs)]):
            B=list(BASEB)
            for i,x in zip(bs,bp): B[i]=x
            for frs in itertools.product(*[((1,2,5) if x in rev else (0,3,4)) for x in G]):
                yield F,B,dict(zip(G,frs))
def outcome(F,B,fm,G):
    s=copy.deepcopy(st0[vm]); s['F']=F; s['B']=[(x,0) for x in B]; s['form']={x:c for x,c in fm.items() if c}
    st=dict(st0); st[vm]=s; ch=g.charts(st)
    oth=[c for c in ch[3] if not any(l[0]=='44' for l in c)]
    ok=oth==[c for c in g.base[3] if not any(l[0]=='44' for l in c)] and ch[2]==g.base[2]
    return [c for c in ch[3] if any(l[0]=='44' and l[1] in G for l in c)],ok
if __name__=='__main__':
    G=[int(x) for x in sys.argv[1].split(',')]; revs=[()]+[tuple(int(y) for y in x.split('+')) for x in sys.argv[2:]]
    tf,tb=tgt(G); n=0; good=[]
    for rv in revs:
        for F,B,fm in configs(G,rv):
            m,ok=outcome(F,B,fm,G); n+=1
            fr=[c for c in m if all(l[2]=='f' for l in c)]; bk=[c for c in m if all(l[2]=='b' for l in c)]
            if ok and fr==tf and set(bk)==tb and len(bk)==len(tb):
                good.append(([x for x in F if x in G],[x for x in B if x in G],fm,[fmt(c) for c in bk]))
    print('group',G,'evals',n,'good',len(good))
    seen=set()
    for x in good:
        if tuple(x[3]) in seen: continue
        seen.add(tuple(x[3])); print(x)
    pickle.dump(good,open('runs/good_%s.pkl'%'_'.join(map(str,G)),'wb'))
