# local evaluator for one material: neighbours on a closure subset, charts of the material only
from h import *
def gidt(t): return (t['vol'],t['mat'])+tuple(t['id'])
class Loc:
    def __init__(s,vm,depth=3,st=None):
        s.vm=vm; st=st or base_state(); T=b.build(st)
        S=set(gidt(t) for t in T if (t['vol'],t['mat'])==vm)
        for _ in range(depth):
            S|=set(x for g in list(S) for x in nb.cand.get(g,()))
        s.S=S; s.sl=b.mats[vm]
        s.others=[i for i,t in enumerate(T) if gidt(t) in S and (t['vol'],t['mat'])!=vm]
        s.v=vm[0]
    def charts(s,st):
        T=b.build({s.vm:st[s.vm]} if True else st) if False else None
        stt=dict(b.state); stt[s.vm]=st[s.vm]
        for k,x in st.items():
            if k!=s.vm: stt[k]=x
        Tf=b.build(stt)
        ids=sorted(s.others+s.sl); Ts=[Tf[i] for i in ids]
        E=rep.neighbours(Ts)
        ch=rep.charts(Ts,E,s.v)
        return [frozenset(lab(Ts[i]) for i in C) for C in ch]
    def score(s,st):
        ch=s.charts(st); m=s.vm[1]
        mine=[c for c in ch if any(l[0]==m for l in c)]
        R=[c for c in RET[s.v] if any(l[0]==m for l in c)]
        k=0
        while k<len(mine) and k<len(R) and mine[k]==R[k]: k+=1
        return k,sum(1 for a,c in zip(mine,R) if a==c),mine,ch
if __name__=='__main__':
    L=Loc((3,'44')); print(len(L.S),len(L.others))
    st=base_state(); t=time.time(); r=L.score(st); print(r[:2],time.time()-t)
    Rr=[c for c in RET[3] if any(l[0]=='44' for l in c)]
    print(len(r[2]),len(Rr))
