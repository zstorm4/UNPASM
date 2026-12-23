# osearch.py vol mat ids forms init.pkl... : one-sided fronts' corner rotations (forms) exhaustively for the given fronts of one
# material, scored by the volume's chart prefix vs rchart_v<vol>.pkl with a local evaluator over the volume and its partners.
import sys,os,pickle,itertools,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
V=int(sys.argv[1]); M=sys.argv[2]; S=[int(x) for x in sys.argv[3].split(',')]; FORMS=tuple(int(x) for x in sys.argv[4].split(','))
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
st0=dict(b.state)
for p in sys.argv[5:]: st0.update(pickle.load(open(p,'rb')))
grp=set(vm for vm in b.mats if vm[0]==V)
for g,s in nb.cand.items():
    if g[0]==V:
        for h in s: grp.add(h[:2])
sl=sorted(i for vm in grp for i in b.mats[vm])
R=[frozenset(l) for n,l,*_ in pickle.load(open('rchart_v%d.pkl'%V,'rb'))]
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
def charts(st):
    T=b.build(st); G=[T[i] for i in sl]; gid=fastnb.gid
    idx={gid(t):k for k,t in enumerate(G)}; n=len(G); EPS=rep.EPS
    same=lambda a,ca,b2,cb: all(abs(a['P'][3*ca+q]-b2['P'][3*cb+q])<EPS for q in range(3))
    def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
    E=[[-1,-1,-1] for _ in G]; nf=[0]*n
    for i in range(n):
        if nf[i]>=3: continue
        near=sorted(j for j in (idx[x] for x in nb.cand.get(gid(G[i]),()) if x in idx) if j>i)
        for j in near:
            if nf[i]>=3: break
            ci=[];cj=[]
            for a in range(3):
                if len(ci)>=2: break
                for bb in range(3):
                    if same(G[i],a,G[j],bb): ci.append(a); cj.append(bb); break
            if len(ci)!=2: continue
            E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
    return [frozenset(lab(G[k]) for k in C) for C in rep.charts(G,E,V)]
def score(st):
    cs=charts(st); k=0
    while k<len(cs) and k<len(R) and cs[k]==R[k]: k+=1
    return k,sum(1 for c in cs if c in set(R))
if __name__=='__main__':
    base=st0[(V,M)]; print('base',score(st0),flush=True); best=None
    for fm in itertools.product(FORMS,repeat=len(S)):
        s=copy.deepcopy(base); f=dict(s.get('form',{})); f.update({t:x for t,x in zip(S,fm) if x}); s['form']=f
        st=dict(st0); st[(V,M)]=s; sc=score(st)
        if best is None or sc>best[0]: best=(sc,fm); print(sc,fm,flush=True)
