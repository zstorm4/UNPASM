# incremental evaluator: neighbour pass per connected component of the partner graph (links only form inside one)
import sys,collections,numpy as np; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
class Fast:
    def __init__(s,w):
        s.w=w; n=w.n; comp=[-1]*n; c=0; s.members=[]
        for i in range(n):
            if comp[i]>=0: continue
            st=[i]; comp[i]=c; L=[]
            while st:
                a=st.pop(); L.append(a)
                for j in w.part[a]:
                    if comp[j]<0: comp[j]=c; st.append(j)
            s.members.append(L); c+=1
        s.comp=comp
    def comp_E(s,c,pos,rot):
        w=s.w; L=sorted(s.members[c],key=lambda r:pos[r])
        if len(L)==1: return {L[0]:[-1,-1,-1]}
        E={r:[-1,-1,-1] for r in L}; nf={r:0 for r in L}
        for ri in L:
            if nf[ri]>=3: continue
            rr=rot[ri]; pi=pos[ri]
            later=sorted((pos[j],j) for j in w.part[ri] if pos[j]>pi)
            for pj,j in later:
                if nf[ri]>=3: break
                M=w.part[ri][j]; rj=rot[j]; ci=[];cj=[]
                for a in range(3):
                    if len(ci)==2: break
                    oa=(a+rr)%3
                    if M[oa]:
                        ci.append(a); cj.append(min((b-rj)%3 for b in M[oa]))
                if len(ci)!=2: continue
                E[ri][EdgeOf(ci[0],ci[1])]=j; nf[ri]+=1
                E[j][EdgeOf(cj[0],cj[1])]=ri; nf[j]+=1
        return E
    def all_E(s,pos,rot):
        E={}
        for c in range(len(s.members)): E.update(s.comp_E(c,pos,rot))
        return E
    def charts(s,vrows_sorted,rot,E,v,RT=None,stop=None):
        # vrows_sorted: rows of volume v in position order. If RT given, stop at first mismatch (returns k, chart k)
        w=s.w; taken=set(); out=[]
        for i in vrows_sorted:
            if i in taken: continue
            n0,ax=w.nrm(i,rot[i]); C=[i]; taken.add(i); st=[i]
            while st:
                k=st.pop()
                for j in E[k]:
                    if j<0 or j in taken or w.vol[j]!=v: continue
                    n1,a1=w.nrm(j,rot[j])
                    d=f32(f32(f32(n0[0]*n1[0])+f32(n0[1]*n1[1]))+f32(n0[2]*n1[2]))
                    if not d>f32(0.9) or a1!=ax: continue
                    taken.add(j); C.append(j); st.append(j)
            if RT is not None:
                q=len(out); fs=frozenset(C)
                if q>=len(RT) or fs!=RT[q]: return q,fs,out
            out.append(frozenset(C))
        return len(out),frozenset(),out
