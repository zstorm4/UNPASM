import sys,itertools
from loc import *
vm=(3,'44'); L=Loc(vm)
FG=[[0],[1,2],[11],[3],[8],[6,9],[7],[12],[13],[5,10,15,16,17,18],[4,14]]
BG=[[2],[0],[1],[3,8],[11],[6],[7],[9],[12,13],[5,15,17,18],[10,16],[14],[4]]
st0=base_state(); base_ch=L.charts(st0)
base_other=[c for c in base_ch if not any(l[0]=='44' for l in c)]
R44=[c for c in RET[3] if any(l[0]=='44' for l in c)]
def mk(fg,bg,fr,br):
    s=copy.deepcopy(st0[vm]); s['F']=[x for g in fg for x in g]; s['B']=[(x,br.get(x,0)) for g in bg for x in g]
    s['form']={t:c for t,c in fr.items() if c}; return s
def gcharts(s,G):
    st=dict(st0); st[vm]=s; ch=L.charts(st)
    oth=[c for c in ch if not any(l[0]=='44' for l in c)]
    mine=[c for c in ch if any(l[0]=='44' and l[1] in G for l in c)]
    return mine,oth==base_other
def target(G): return [c for c in R44 if any(l[1] in G for l in c)]
def perms(groups,G):
    # permutations of G's members over their slots such that G's charts still start in the same order
    flat=[x for g in groups for x in g]; slots=[i for i,x in enumerate(flat) if x in G]; mem=[flat[i] for i in slots]
    cid={x:k for k,g in enumerate(groups) for x in g}
    for p in itertools.permutations(mem):
        seen=[]
        for x in p:
            if cid[x] not in seen: seen.append(cid[x])
        if seen!=sorted(seen): continue
        f=list(flat)
        for i,x in zip(slots,p): f[i]=x
        yield [f]
def solve(G,fr0=None,br0=None,limit=None):
    G=set(G); tgt=target(G); sols=[]; n=0
    Gl=sorted(G)
    for fg in perms(FG,G):
        for bg in perms(BG,G):
            for frs in itertools.product((0,3,4),repeat=len(Gl)):
                for brs in itertools.product(range(3),repeat=len(Gl)):
                    fr=dict(fr0 or {}); br=dict(br0 or {})
                    fr.update(zip(Gl,frs)); br.update(zip(Gl,brs))
                    mine,ok=gcharts(mk(fg,bg,fr,br),G); n+=1
                    if ok and mine==tgt: sols.append((fg,bg,dict(zip(Gl,frs)),dict(zip(Gl,brs))))
    return sols,n,tgt
if __name__=='__main__':
    G=[int(x) for x in sys.argv[1].split(',')]
    t=time.time(); sols,n,tgt=solve(G); print('group',G,'evals',n,'solutions',len(sols),round(time.time()-t))
    print('target',[fmt(c) for c in tgt])
    for s in sols[:10]: print(s[2],s[3],[g for g in s[0] if set(g)&set(G)],[g for g in s[1] if set(g)&set(G)])
    pickle.dump(sols,open('runs/grp_%s.pkl'%'_'.join(map(str,G)),'wb'))
