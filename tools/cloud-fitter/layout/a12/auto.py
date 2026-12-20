# iterative constrained-permutation solver for one single-sided material (fronts only)
import sys,itertools,random
from gen import *
v=int(sys.argv[1]); mat=sys.argv[2]; inp=sys.argv[3]; outp=sys.argv[4]; budget=float(sys.argv[5]); maxperm=int(sys.argv[6]) if len(sys.argv)>6 else 60000
vm=(v,mat); st=base_state()
for f in inp.split(','): st.update(pickle.load(open(f,'rb')))
g=Gen([vm])
def pv(st):
    p,ch=pref(st,(3,2)); return p,ch
t0=time.time(); random.seed(0)
while time.time()-t0<budget:
    p,ch=pv(st); k=p[0] if v==3 else p[1]; c0=counts(st)
    print('pref',p,c0,round(time.time()-t0),flush=True)
    ours=ch[v][k]; R=RET[v]
    if not any(l[0]==mat for l in R[k]) : print('first mismatch not in',mat,fmt(R[k])[:80],'|',fmt(ours)[:80]); break
    Gs=set(l[1] for l in ours if l[0]==mat)|set(l[1] for l in R[k] if l[0]==mat)
    Rc=[c for c in R if any(l[0]==mat and l[1] in Gs for l in c)]
    Gs|=set(l[1] for c in Rc for l in c if l[0]==mat)
    G=sorted(Gs); Rv=[c for c in R if any(l[0]==mat and l[1] in Gs for l in c)]
    if any(l[0]!=mat or l[2]!='f' for c in Rv for l in c): print('mixed chart',[fmt(c) for c in Rv]); break
    g.st0=st; g.base=g.charts(st)
    F0=st[vm]['F']; slots=sorted(F0.index(x) for x in G)
    cid={x:kk for kk,c in enumerate(Rv) for (_,x,_) in c}
    def others(chh): return [c for c in chh[v] if not any(l[0]==mat and l[1] in Gs for l in c)]
    oth0=others(g.base)
    print(' group',G,'charts',[fmt(c) for c in Rv],flush=True)
    good=[]; n=0
    allp=itertools.permutations(G)
    for pp in allp:
        s_=[]
        for x in pp:
            if cid[x] not in s_: s_.append(cid[x])
        if s_!=sorted(s_): continue
        n+=1
        if n>maxperm: break
        F=list(F0)
        for i,x in zip(slots,pp): F[i]=x
        s=copy.deepcopy(st[vm]); s['F']=F; st2=dict(st); st2[vm]=s; chh=g.charts(st2)
        mine=[c for c in chh[v] if any(l[0]==mat and l[1] in Gs for l in c)]
        if mine==Rv and others(chh)==oth0: good.append(s)
        if len(good)>=300: break
    print(' perms',n,'good',len(good),flush=True)
    if not good:
        # expand: add the charts of the group's neighbours (same material), sample constrained random orders
        nbr=set()
        for x in G:
            for gg in nb.cand.get((v,mat,x,False),()):
                if gg[0]==v and gg[1]==mat: nbr.add(gg[2])
        Gs2=set(Gs)|nbr
        Rv2=[c for c in R if any(l[0]==mat and l[1] in Gs2 for l in c)]
        if any(l[0]!=mat or l[2]!='f' for c in Rv2 for l in c): print('mixed'); break
        Gs2=set(l[1] for c in Rv2 for l in c)
        F0=st[vm]['F']; G2=sorted(Gs2); slots=sorted(F0.index(x) for x in G2)
        # only the charts at or after k change; earlier charts (all matched) must stay matched
        tgt=[c for c in Rv2]
        def oth2(chh): return [c for c in chh[v] if not any(l[0]==mat and l[1] in Gs2 for l in c)]
        o20=oth2(g.base); print(' expand',len(G2),[fmt(c) for c in Rv2],flush=True)
        n=0; tt=time.time()
        while time.time()-tt<float(sys.argv[7] if len(sys.argv)>7 else 120) and len(good)<100:
            order=[]
            seeds=[random.choice(sorted(l[1] for l in c)) for c in Rv2]
            order=list(seeds)
            for c,sd in zip(Rv2,seeds):
                for l in c:
                    x=l[1]
                    if x==sd: continue
                    p0=order.index(sd); order.insert(random.randint(p0+1,len(order)),x)
            F=list(F0)
            for i,x in zip(slots,order): F[i]=x
            s=copy.deepcopy(st[vm]); s['F']=F; st2=dict(st); st2[vm]=s; chh=g.charts(st2); n+=1
            mine=[c for c in chh[v] if any(l[0]==mat and l[1] in Gs2 for l in c)]
            if mine==Rv2 and oth2(chh)==o20: good.append(s)
        print(' sampled',n,'good',len(good),flush=True)
        if not good: break
    best=None
    for s in random.sample(good,min(40,len(good))):
        st2=dict(st); st2[vm]=s; p2,_=pv(st2); c2=counts(st2); key=(p2[0] if v==3 else p2[1],c2[v],p2)
        if best is None or key>best[0]: best=(key,s)
    if best[0][0]<=k: print(' no progress',best[0]); break
    st[vm]=best[1]; pickle.dump({vm:st[vm]},open(outp,'wb'))
print('END',pv(st)[0],counts(st))
