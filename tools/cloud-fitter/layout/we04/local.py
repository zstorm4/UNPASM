# local.py: fast evaluator for a group of materials whose neighbour candidates stay inside the group
import sys,os,pickle,collections; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *; import rep,fastnb
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
class Local:
    def __init__(s,b,nb,group):
        s.b=b; s.nb=nb; s.group=group
        s.R={}
        for v in set(v for v,m in group):
            p=os.path.join(D,'rchart_v%d.pkl'%v)
            if os.path.exists(p): seq=[frozenset(l) for n,l,*_ in pickle.load(open(p,'rb'))]
            else: seq=pickle.load(open(os.path.join(D,'rset_v%d.pkl'%v),'rb'))
            ms=set(m for w,m in group if w==v)
            s.R[v]=[c for c in seq if any(x[0] in ms for x in c)]
        s.RS={v:set(c) for v,c in s.R.items()}
        s.sl=sorted(i for vm in group for i in b.mats[vm])
    def charts(s,st):
        T=s.b.build(st); sl=s.sl; G=[T[i] for i in sl]; gid=fastnb.gid
        idx={gid(t):k for k,t in enumerate(G)}; n=len(G); EPS=rep.EPS
        same=lambda a,ca,b2,cb: all(abs(a['P'][3*ca+q]-b2['P'][3*cb+q])<EPS for q in range(3))
        def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
        E=[[-1,-1,-1] for _ in G]; nf=[0]*n
        for i in range(n):
            if nf[i]>=3: continue
            near=sorted(j for j in (idx[x] for x in s.nb.cand.get(gid(G[i]),()) if x in idx) if j>i)
            for j in near:
                if nf[i]>=3: break
                ci=[];cj=[]
                for a in range(3):
                    if len(ci)>=2: break
                    for bb in range(3):
                        if same(G[i],a,G[j],bb): ci.append(a); cj.append(bb); break
                if len(ci)!=2: continue
                E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
        out={}
        for v in s.R:
            out[v]=[frozenset(lab(G[k]) for k in C) for C in rep.charts(G,E,v)]
        return out
    def score(s,st):
        ch=s.charts(st); tot=0; pre=0; det={}
        for v,cs in ch.items():
            m=sum(1 for c in cs if c in s.RS[v]); k=0
            while k<len(cs) and k<len(s.R[v]) and cs[k]==s.R[v][k]: k+=1
            tot+=m; pre+=k; det[v]=(m,len(cs),len(s.R[v]),k)
        return (tot,pre),det
