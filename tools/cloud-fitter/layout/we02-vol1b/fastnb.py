# fast neighbours: candidate pairs precomputed once by geometry identity
import sys,os,collections; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import rep, fsim
EPS=rep.EPS
def gid(t):
    return (t['vol'],t['mat'])+tuple(t['id']) if 'id' in t else None
class NB:
    def __init__(s,T):
        E=None
        # all candidate pairs using rep's grid on base T, ignoring the nf cap
        s.cand=collections.defaultdict(set)
        import math
        grid=collections.defaultdict(list); cell=lambda x: math.floor(x/EPS)
        for i,t in enumerate(T):
            for c in range(3): grid[(cell(t['P'][3*c]),cell(t['P'][3*c+1]),cell(t['P'][3*c+2]))].append(i)
        def ccr(t):
            o=[];cc=[]
            for k in range(3):
                v=[t['P'][k],t['P'][3+k],t['P'][6+k]]; lo,hi=min(v),max(v); c=(lo+hi)*0.5; cc.append(c); o.append(hi-c)
            return cc,math.sqrt(sum(x*x for x in o))
        CR=[ccr(t) for t in T]
        for i,t in enumerate(T):
            near=set()
            for c in range(3):
                x,y,z=(cell(t['P'][3*c+q]) for q in range(3))
                for dx in (-1,0,1):
                    for dy in (-1,0,1):
                        for dz in (-1,0,1):
                            near.update(grid.get((x+dx,y+dy,z+dz),()))
            near.discard(i)
            for j in near:
                fd=CR[i][1]+CR[j][1]
                if any(abs(CR[i][0][k]-CR[j][0][k])>fd for k in range(3)): continue
                sh=0
                for a in range(3):
                    if any(all(abs(t['P'][3*a+q]-T[j]['P'][3*b+q])<EPS for q in range(3)) for b in range(3)): sh+=1
                if sh>=2: s.cand[gid(t)].add(gid(T[j]))
    def neighbours(s,T):
        n=len(T); idx={gid(t):i for i,t in enumerate(T)}
        same=lambda a,ca,b,cb: all(abs(a['P'][3*ca+q]-b['P'][3*cb+q])<EPS for q in range(3))
        def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
        E=[[-1,-1,-1] for _ in T]; nf=[0]*n
        for i in range(n):
            if nf[i]>=3: continue
            g=gid(T[i]); near=sorted(j for j in (idx[x] for x in s.cand.get(g,())) if j>i)
            for j in near:
                if nf[i]>=3: break
                ci=[];cj=[]
                for a in range(3):
                    if len(ci)>=2: break
                    for b in range(3):
                        if same(T[i],a,T[j],b): ci.append(a); cj.append(b); break
                if len(ci)!=2: continue
                E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
        return E
def install(base):
    nb=NB(base.build(base.state))
    rep.neighbours=nb.neighbours; fsim.rep.neighbours=nb.neighbours
    return nb
