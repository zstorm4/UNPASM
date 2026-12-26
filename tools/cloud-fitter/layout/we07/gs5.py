# placement-prefix search: objective (first chart off retail's place, triangles in charts at retail's place), exact packer
# on chart granularity with a cached skyline prefix. Moves as gs3 (block moves, rotations, local perms, wide singles, beam).
# usage: gs4.py vol state_in|base out_prefix seconds seed
import os,sys,pickle,time,random,itertools,collections; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
from fast7 import Fast
from numpy.lib.stride_tricks import sliding_window_view
D='/home/user/work/we07/swarm/agentC/'
w=pickle.load(open(D+'w_base.pkl','rb')); RET=pickle.load(open(D+'ret2.pkl','rb'))
v=int(sys.argv[1]); st=base_state(w) if sys.argv[2]=='base' else pickle.load(open(sys.argv[2],'rb'))
out=sys.argv[3]; TL=float(sys.argv[4]); random.seed(int(sys.argv[5]))
F=Fast(w); PERMN=int(os.environ.get('PERMN','7')); BEAM=int(os.environ.get('BEAM','20')); BEAMW=int(os.environ.get('BEAMW','300'))
RB={c[0]:(c[1],c[2]) for c in RET[v]}; RTORD=[c[0] for c in RET[v]]; RIDX={c:i for i,c in enumerate(RTORD)}
tri2ret={}
for c in RTORD:
    for r in c: tri2ret[r]=c
vrows=set(int(i) for i in np.nonzero(w.vol==v)[0]); VR=sorted(vrows)
PW,PH=PAGE[v]
BOXC={}
def box(fs):
    b=BOXC.get(fs)
    if b is None:
        rows=list(fs); ax=None
        b=None
    return b
def chart_boxes(chs,rot):
    out=[]
    for ax,C,seed in chs:
        key=(frozenset(C),seed,rot[seed])
        b=BOXC.get(key)
        if b is None:
            B=w.boxes(C,[(ax,list(range(len(C))))],LUM)[0]; b=(B[0],B[1]); BOXC[key]=b
        out.append(b)
    return out
class Packer:
    def __init__(s): s.sets=[]; s.tops=[np.zeros(PW,dtype=np.int64)]; s.res=[]
    def run(s,sets,boxes,commit=False,quick=False):
        d=0
        while d<len(sets) and d<len(s.sets) and sets[d]==s.sets[d]: d+=1
        Top=s.tops[d].copy(); tops=s.tops[:d+1] if commit else None; res=list(s.res[:d])
        first=None; cnt=sum(len(sets[i]) for i in range(d) if res[i])
        for i in range(d):
            if not res[i] and first is None: first=i
        for i in range(d,len(sets)):
            bw,bh=boxes[i]; ww=min(max(bw,6),PW); hh=min(max(bh,6),PH)
            mx=sliding_window_view(Top,ww).max(axis=1); m=int(mx.min()); x=int(np.argmax(mx==m))
            if m+hh>PH: return (first if first is not None else i,-10**6),None
            Top[x:x+ww]=m+hh
            ok=RB.get(sets[i])==(x,m); res.append(ok)
            if ok: cnt+=len(sets[i])
            elif first is None:
                first=i
                if quick:
                    sk=sets[i]; rc=tri2ret.get(min(sk,key=lambda r:0),frozenset())
                    return (first,-len(sk^tri2ret.get(next(iter(sk)),frozenset()))),None
            if commit: tops.append(Top.copy())
        if commit: s.sets=list(sets); s.tops=tops; s.res=res
        return (first if first is not None else len(sets),cnt),res
def posrot(st):
    pos={};rot={};p=0
    for key,ts in st:
        for row,r in ts: pos[row]=p; rot[row]=r; p+=1
    return pos,rot
def charts_v(pos,rot,E):
    taken=set(); out=[]
    for i in sorted(VR,key=lambda r:pos[r]):
        if i in taken: continue
        n0,ax=w.nrm(i,rot[i]); C=[i]; taken.add(i); stk=[i]
        while stk:
            k=stk.pop()
            for j in E[k]:
                if j<0 or j in taken or w.vol[j]!=v: continue
                n1,a1=w.nrm(j,rot[j])
                d=f32(f32(f32(n0[0]*n1[0])+f32(n0[1]*n1[1]))+f32(n0[2]*n1[2]))
                if not d>f32(0.9) or a1!=ax: continue
                taken.add(j); C.append(j); stk.append(j)
        out.append((ax,C,i))
    return out
# boxes need the rotated normal's axis only via ax (seed); corner positions don't rotate the box.
def boxes_for(chs):
    out=[]
    for ax,C,seed in chs:
        key=(frozenset(C),ax)
        b=BOXC.get(key)
        if b is None:
            P=w.P[C].reshape(-1,3); L=f32(LUM); inv=float(f32(1)/L); sz=[]
            for q in range(3):
                l=float(f32(float(L)*math.floor(rnd3(P[:,q].min())*inv))); h=float(f32(float(L)*math.ceil(rnd3(P[:,q].max())*inv)))
                sz.append(int((h-l)*inv)+5)
            u=1 if ax==0 else 0; vv=1 if ax==2 else 2; b=(sz[u],sz[vv]); BOXC[key]=b
        out.append(b)
    return out
VRall={u:[int(r) for r in np.nonzero(w.vol==u)[0]] for u in range(7)}
pos0,rot0=posrot(st); E0=F.all_E(pos0,rot0)
REF_CH={u:F.charts(sorted(VRall[u],key=lambda r:pos0[r]),rot0,E0,u)[2] for u in range(7) if u!=v}
def full(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ok=set()
    for u in range(7): ok|=set(w.score(S,R,E,u,True)[6])
    return ok
okall0=full(st); REF_OK={u:set(r for r in okall0 if w.vol[r]==u) for u in range(7)}
blk={}
for bi,(key,ts) in enumerate(st):
    for q,(row,r) in enumerate(ts): blk[row]=bi
PK=Packer()
cur_E=E0
NRM={}
def joinable(a,b,rot):
    na,aa=w.nrm(a,rot[a]); nb,ab=w.nrm(b,rot[b])
    if aa!=ab: return False
    d=f32(f32(f32(na[0]*nb[0])+f32(na[1]*nb[1]))+f32(na[2]*nb[2])); return d>f32(0.9)
def linkbad(X,E,rot,pos=None):
    bad=0
    for r in X:
        cr=tri2ret.get(r)
        for j in E[r]:
            if j<0 or w.vol[j]!=v: continue
            if tri2ret.get(j) is not cr and joinable(r,j,rot): bad+=1
    seen=set()
    for r in X:
        c=tri2ret.get(r)
        if c is None or c in seen: continue
        seen.add(c)
        if pos is None:
            L=list(c); adj={x:set() for x in L}
            for x in L:
                for j in E[x]:
                    if j in adj: adj[x].add(j); adj[j].add(x)
            comp=0; vis=set()
            for x in L:
                if x in vis: continue
                comp+=1; stk=[x]; vis.add(x)
                while stk:
                    y=stk.pop()
                    for z in adj[y]:
                        if z not in vis: vis.add(z); stk.append(z)
            bad+=2*(comp-1)
        else:
            sd=min(c,key=lambda x:pos[x]); vis={sd}; stk=[sd]
            while stk:
                y=stk.pop()
                for z in E[y]:
                    if z in c and z not in vis and joinable(sd,z,rot): vis.add(z); stk.append(z)
            bad+=len(c)-len(vis)
    return bad
def evaluate(s2,changed,commit=False,quick=False):
    pos,rot=posrot(s2); E=dict(cur_E)
    comps=set(F.comp[r] for r in changed)
    for c in comps: E.update(F.comp_E(c,pos,rot))
    chs=charts_v(pos,rot,E); sets=[frozenset(C) for ax,C,s_ in chs]
    o,res=PK.run(sets,boxes_for(chs),commit,quick)
    return o,pos,rot,E,comps,(chs,sets,res)
def foreign_ok(pos,rot,E,comps):
    if os.environ.get('NOFOREIGN'): return True
    bad=set()
    for c in comps:
        for r in F.members[c]:
            u=int(w.vol[r])
            if u!=v and E[r]!=cur_E[r]: bad.add(u)
    bad=[u for u in bad if F.charts(sorted(VRall[u],key=lambda r:pos[r]),rot,E,u)[2]!=REF_CH[u]]
    if not bad: return True
    S=sorted(pos,key=lambda r:pos[r]); R=[rot[r] for r in S]; El=w.neighbours(S,R)
    for u in bad:
        if not REF_OK[u]<=set(w.score(S,R,El,u,True)[6]): return False
    return True
def apply(st,mv):
    s2=list(st)
    if mv[0]=='rot':
        x,d=mv[1],mv[2]; bi=blk[x]; ts=[list(e) for e in s2[bi][1]]
        for e in ts:
            if e[0]==x: e[1]=(e[1]+d)%3
        s2[bi]=(s2[bi][0],ts); return s2,{x}
    if mv[0]=='defer':
        C,anchor,rr=mv[1],mv[2],mv[3]; bi=blk[anchor]; ts=[list(e) for e in s2[bi][1]]
        ids=[q[0] for q in ts]; mem=[e for e in ts if e[0] in C]
        if not mem or anchor in C: return None,None
        lo=min(ids.index(e[0]) for e in mem)
        ts=[e for e in ts if e[0] not in C]; j=[q[0] for q in ts].index(anchor)+1
        mem[0][1]=(mem[0][1]+rr)%3; ts[j:j]=mem; s2[bi]=(s2[bi][0],ts)
        return s2,set(q[0] for q in ts[lo:j+len(mem)])
    if mv[0]=='chart':
        C,anchor,rev,rr=mv[1],mv[2],mv[3],mv[4]; bi=blk[anchor]; ts=[list(e) for e in s2[bi][1]]
        mem=[e for e in ts if e[0] in C]
        if not mem: return None,None
        mem.sort(key=lambda e:[q[0] for q in ts].index(e[0]),reverse=rev)
        ids=[q[0] for q in ts]; lo=min(ids.index(e[0]) for e in mem+[[anchor]])
        ts=[e for e in ts if e[0] not in C]; j=[q[0] for q in ts].index(anchor) if anchor not in C else lo
        mem[0][1]=(mem[0][1]+rr)%3
        ts[j:j]=mem; s2[bi]=(s2[bi][0],ts)
        return s2,set(q[0] for q in ts[min(j,lo):])
    if mv[0]=='perm':
        bi,rows,perm=mv[1],mv[2],mv[3]; ts=list(s2[bi][1]); idx=[q for q,e in enumerate(ts) if e[0] in rows]
        ents=[ts[q] for q in idx]
        for q,p in zip(idx,perm): ts[q]=ents[p]
        s2[bi]=(s2[bi][0],ts); return s2,set(rows)
    x,y,after=mv[1],mv[2],mv[3]
    if blk[x]!=blk[y] or x==y: return None,None
    bi=blk[x]; ts=list(s2[bi][1]); i=[e[0] for e in ts].index(x); e=ts.pop(i)
    j=[e2[0] for e2 in ts].index(y); j2=j+(1 if after else 0); ts.insert(j2,e)
    lo,hi=min(i,j2),max(i,j2)
    s2[bi]=(s2[bi][0],ts); return s2,set(q[0] for q in ts[lo:hi+1])
def seqmv(st,mvs):
    ch=set()
    for m in mvs:
        st,c=apply(st,m)
        if st is None: return None,None
        ch|=c
    return st,ch
o,pos,rot,E,_,info=evaluate(st,set(),True); NOLOSS=not os.environ.get('ALLOWLOSS'); BASEPLACED=set(info[1][i] for i in range(len(info[1])) if info[2][i]); print('start',o,len(okall0),flush=True)
best_n=len(okall0); t0=time.time()
while time.time()-t0<TL:
    k=o[0]; chs,sets,res=info
    if k>=len(sets): break
    sk=sets[k]
    placed=set(sets[i] for i in range(k))
    nxt=[c for c in RTORD if c not in placed][:2]
    X=set(sk)|set().union(*[tri2ret.get(r,frozenset()) for r in sk])|set().union(*nxt)
    Xp=set(X)
    for x in X: Xp|={j for j in w.part[x] if j in vrows}
    anchors=set(X)
    for bi in set(blk[x] for x in X): anchors.add(st[bi][1][0][0])
    cands=[]
    for x in Xp:
        if not os.environ.get('NOROT'): cands+=[('rot',x,1),('rot',x,2)]
        for y in anchors: cands+=[('mv',x,y,False),('mv',x,y,True)]
    random.shuffle(cands); tried=[(c,) for c in cands[:800]]
    seedk=chs[k][2]
    macros=[]
    for C in nxt:
        for rev in (False,True):
            for rr in ((0,) if os.environ.get('NOROT') else (0,1,2)):
                macros.append((('chart',C,seedk,rev,rr),))
                for m2 in random.sample(cands,min(len(cands),60)): macros.append((('chart',C,seedk,rev,rr),m2))
    rc=tri2ret.get(seedk)
    if rc is not None and rc in RIDX:
        ri=RIDX[rc]; pos_=posrot(st)[0]
        for back in (1,2,3,5,8,13,21,34,55):
            if ri-back<0: break
            pc=RTORD[ri-back]; an=max(pc,key=lambda r:pos_[r])
            if blk.get(an)==blk.get(seedk):
                for rr in ((0,) if os.environ.get('NOROT') else (0,1,2)): macros.append((('defer',rc,an,rr),))
    tried=macros+tried
    loc=set(X); lvl={x:0 for x in loc}
    for L_ in (1,2):
        for x in [y for y in loc if lvl[y]==L_-1]:
            for j in w.part[x]:
                if j in vrows and j not in loc: loc.add(j); lvl[j]=L_
    byb=collections.defaultdict(list)
    for x in loc: byb[blk[x]].append(x)
    perms=[]
    for bi,L in byb.items():
        p={e[0]:q for q,e in enumerate(st[bi][1])}
        core=[x for x in L if lvl[x]==0]
        if not core: continue
        cpos=[p[x] for x in core]
        L=sorted(L,key=lambda x:(lvl[x],min(abs(p[x]-c) for c in cpos)))
        L2=sorted(L[:PERMN],key=lambda x:p[x])
        if len(L2)<2: continue
        for perm in itertools.permutations(range(len(L2))):
            if perm!=tuple(range(len(L2))): perms.append((('perm',bi,set(L2),perm),))
    random.shuffle(perms); perms=perms[:1500]
    wide=[]
    for x in loc:
        ts=st[blk[x]][1]
        for e in ts[::max(1,len(ts)//150)]:
            if e[0]!=x: wide.append((('mv',x,e[0],False),))
    random.shuffle(wide); wide=wide[:2000]
    XL=set(X)
    for x in list(X):
        for j in w.part[x]:
            if j in vrows and j in tri2ret: XL|=tri2ret[j] if len(tri2ret[j])<80 else {j}
    _p,_r=posrot(st); ocur=-linkbad(XL,cur_E,_r,_p)
    best=None; nev=0; scored=[]
    for si,stage in enumerate((tried,perms,wide,'beam')):
        if stage=='beam':
            scored.sort(key=lambda q:q[0],reverse=True); top=[m for o2,m in scored[:BEAM]]
            pool=tried+wide; stage=[]
            for m in top: stage+=[m+c for c in random.sample(pool,min(len(pool),BEAMW))]
        for mvs in stage:
            s2,chg=seqmv(st,mvs)
            if s2 is None: continue
            o2,pos,rot,E,comps,inf2=evaluate(s2,chg,quick=True); nev+=1
            if o2[0]>o[0]: o2,pos,rot,E,comps,inf2=evaluate(s2,chg)
            lb=linkbad(XL,E,rot,pos); o2=(o2[0],-lb)
            if si<3 and len(mvs)==1 and o2[0]==o[0] and o2!=o: scored.append((o2,mvs))
            if (o2[0]>o[0] or (o2[0]==o[0] and o2[1]>ocur)) and (best is None or o2>best[0]):
                if o2[0]==o[0]:
                    _f,_p,_r,_E,_c,_inf=evaluate(s2,chg)
                    if _f[1]<o[1]: continue
                if NOLOSS:
                    if inf2[2] is None:
                        _o,pos,rot,E,comps,inf2=evaluate(s2,chg)
                    chs2,sets2,res2=inf2
                    if res2 is None or not BASEPLACED<=set(sets2[i] for i in range(len(sets2)) if res2[i]): continue
                if foreign_ok(pos,rot,E,comps): best=(o2,s2,mvs)
        if best is not None and (best[0][0]>o[0] or si>=1): break
    if best is None:
        print('stuck',o,round(time.time()-t0),'evals',nev,flush=True); break
    ob,st,mv=best; pass
    pos,rot=posrot(st); cur_E=F.all_E(pos,rot); o,pos,rot,E,_,info=evaluate(st,set(),True)
    ok=full(st); lost=len(okall0-ok)
    print(round(time.time()-t0),'obj',o,'link',ob[1],'was',ocur,'full',len(ok),'lost',lost,'evals',nev,str(mv)[:150],flush=True)
    pickle.dump(st,open(out+'_last.pkl','wb'))
    if lost==0 and len(ok)>best_n: best_n=len(ok); pickle.dump(st,open(out+'_noloss.pkl','wb'))
print('end',o,best_n)
