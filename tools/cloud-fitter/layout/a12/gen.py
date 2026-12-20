# general local evaluator over several materials; variables: per (vm,t): front form, back rot; per vm: F,B orders
import itertools
from h import *
def gidt(t): return (t['vol'],t['mat'])+tuple(t['id'])
REVF={0:0,1:1,2:1,3:0,4:0,5:1}
PERM[5]=(2,1,0); REV[5]=True
class Gen:
    def __init__(s,vms,depth=3):
        s.vms=vms; st=base_state(); s.st0=st; T=b.build(st)
        S=set(gidt(t) for t in T if (t['vol'],t['mat']) in vms)
        for _ in range(depth): S|=set(x for g in list(S) for x in nb.cand.get(g,()))
        s.base_ids=S
        s.sl=sorted(set(i for vm in vms for i in b.mats[vm]))
        s.others=[i for i,t in enumerate(T) if gidt(t) in S and (t['vol'],t['mat']) not in vms]
        s.ids=sorted(s.others+s.sl)
        s.base=s.charts(st)
    def charts(s,st):
        Tf=b.build(st); Ts=[Tf[i] for i in s.ids]; E=rep.neighbours(Ts)
        return {v:[frozenset(lab(Ts[i]) for i in C) for C in rep.charts(Ts,E,v)] for v in (2,3)}
def target_ok(ch,base,v,mat,G):
    """charts of (v,mat) members in G must equal retail's (in order); all other local charts equal base's"""
    R=[c for c in RET[v] if any(l[0]==mat and l[1] in G for l in c)]
    mine=[c for c in ch[v] if any(l[0]==mat and l[1] in G for l in c)]
    return mine,R
import fastnb as _fnb
def nb_local(T):
    s=nb; n=len(T); idx={_fnb.gid(t):i for i,t in enumerate(T)}
    same=lambda a,ca,bb,cb: all(abs(a['P'][3*ca+q]-bb['P'][3*cb+q])<_fnb.EPS for q in range(3))
    def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
    E=[[-1,-1,-1] for _ in T]; nf=[0]*n
    for i in range(n):
        if nf[i]>=3: continue
        near=sorted(j for j in (idx.get(x,-1) for x in s.cand.get(_fnb.gid(T[i]),())) if j>i)
        for j in near:
            if nf[i]>=3: break
            ci=[];cj=[]
            for a in range(3):
                if len(ci)>=2: break
                for bb in range(3):
                    if same(T[i],a,T[j],bb): ci.append(a); cj.append(bb); break
            if len(ci)!=2: continue
            E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
    return E
def _charts(s,st):
    Tf=b.build(st); Ts=[Tf[i] for i in s.ids]; E=nb_local(Ts)
    return {v:[frozenset(lab(Ts[i]) for i in C) for C in rep.charts(Ts,E,v)] for v in (2,3)}
Gen.charts=_charts
