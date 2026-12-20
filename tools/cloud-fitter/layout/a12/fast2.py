import sys,random
from gen import *
vols_mats=[k for k in b.mats if k[0]==2]
class F2:
    def __init__(s,st):
        T=b.build(st); S=set(gidt(t) for t in T if t['vol']==2)
        for _ in range(2): S|=set(x for g in list(S) for x in nb.cand.get(g,()))
        s.ids=sorted(i for i,t in enumerate(T) if gidt(t) in S)
    def ev(s,st):
        Tf=b.build(st); Ts=[Tf[i] for i in s.ids]; E=nb_local(Ts); ch=rep.charts(Ts,E,2); pk=pack(Ts,ch,2)
        if pk is None: return -1,0
        at=0; k=None
        for n,(C,Mn,au,av,x,bb) in enumerate(pk):
            for i in C:
                t=Ts[i]; mu=b.retail[(t['vol'],t['mat'])+t['id']]; ok=True
                for c in range(3):
                    u=(t['P'][3*c+au]-Mn[au])/8.8+x+0.5; vv=(t['P'][3*c+av]-Mn[av])/8.8+bb+0.5
                    m2=mu.get(tuple(round(q,3) for q in t['P'][3*c:3*c+3]))
                    if m2 is None or abs(u-m2[0])>0.6 or abs(vv-m2[1])>0.6: ok=False
                at+=ok
        lb=[frozenset(lab(Ts[i]) for i in C) for C in ch]; k=0
        while k<len(lb) and k<len(RET[2]) and lb[k]==RET[2][k]: k+=1
        return at,k
if __name__=='__main__':
    inp=sys.argv[1]; outp=sys.argv[2]; budget=float(sys.argv[3]); vm=(2,'26')
    st=base_state()
    for f in inp.split(','): st.update(pickle.load(open(f,'rb')))
    f2=F2(st); t=time.time(); cur=f2.ev(st); print('start',cur,counts(st)[2],round(time.time()-t,3),flush=True)
    t0=time.time(); random.seed(int(sys.argv[4]) if len(sys.argv)>4 else 0)
    while time.time()-t0<budget:
        _,k=cur; F=st[vm]['F']
        # window: triangles of retail charts k-3..k+12 of this material
        W=set(l[1] for c in RET[2][max(0,k-3):k+12] for l in c if l[0]=='26')
        best=None; tried=0
        for x in sorted(W):
            for j in range(max(0,F.index(x)-25),min(len(F),F.index(x)+25)):
                s=copy.deepcopy(st[vm]); s['F'].remove(x); s['F'].insert(j,x); st2=dict(st); st2[vm]=s
                r=f2.ev(st2); tried+=1
                if r>cur and (best is None or r>best[0]): best=(r,s,x,j)
            if time.time()-t0>budget: break
        if not best: print('stuck',cur,tried,flush=True); break
        st[vm]=best[1]; cur=best[0]; print('step',best[2],best[3],cur,tried,round(time.time()-t0),flush=True)
        pickle.dump({vm:st[vm]},open(outp,'wb'))
    print('END',cur,counts(st))
