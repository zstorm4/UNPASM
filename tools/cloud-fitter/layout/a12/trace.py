from gen import *
import fastnb
def trace(st,watch):
    T=b.build(st); s=nb; n=len(T); idx={fastnb.gid(t):i for i,t in enumerate(T)}
    same=lambda a,ca,bb,cb: all(abs(a['P'][3*ca+q]-bb['P'][3*cb+q])<fastnb.EPS for q in range(3))
    def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
    E=[[-1,-1,-1] for _ in T]; nf=[0]*n; L=lambda i:'%d.%s:%d%s'%((T[i]['vol'],)+lab(T[i]))
    W=set(i for i,t in enumerate(T) if (t['vol'],)+lab(t) in watch)
    for i in range(n):
        if nf[i]>=3:
            if i in W: print('skip',L(i),'nf',nf[i])
            continue
        g=fastnb.gid(T[i]); near=sorted(j for j in (idx[x] for x in s.cand.get(g,())) if j>i)
        for j in near:
            if nf[i]>=3: break
            ci=[];cj=[]
            for a in range(3):
                if len(ci)>=2: break
                for bb in range(3):
                    if same(T[i],a,T[j],bb): ci.append(a); cj.append(bb); break
            if len(ci)!=2: continue
            if i in W or j in W:
                print('link %s[%d]%s <- %s  %s[%d]%s <- %s'%(L(i),edge(*ci),'(was %s)'%L(E[i][edge(*ci)]) if E[i][edge(*ci)]>=0 else '',L(j),L(j),edge(*cj),'(was %s)'%L(E[j][edge(*cj)]) if E[j][edge(*cj)]>=0 else '',L(i)))
            E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
    for i in sorted(W): print(L(i),'E',[L(j) if j>=0 else '-' for j in E[i]],'nf',nf[i])
if __name__=='__main__':
    import sys
    st=base_state(); s=copy.deepcopy(st[(3,'44')]); s['B']=[(t,0) for t in [2,0,1,3,8,11,6,7,9,12,13,5,15,17,18,10,16,14,4]]; st[(3,'44')]=s
    w=set((3,'44',t,x) for t in (1,2,11) for x in 'fb')|set((2,'25',t,x) for t in (0,14) for x in 'fb')
    trace(st,w)
