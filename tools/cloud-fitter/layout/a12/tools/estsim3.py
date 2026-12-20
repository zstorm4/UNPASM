import sys,pickle,numpy as np,os
sys.path.insert(0,'/home/user/work/we06/swarm/agent11')
from load import load
class Est:
    def __init__(s,base):
        A,Bt,T=load('/home/user/pasm/bakes/we06multi06/r29-a/we06multi06.lmv')
        rows=pickle.load(open('/home/user/work/we06/swarm/agent11/rows29.pkl','rb')); s.N=len(rows)*4
        E=np.array([r['e'] for r in rows]); off=np.array([r['off']>0.01 for r in rows]); area=np.array([r['area'] for r in rows]); m=np.array([r['m'] for r in rows])
        bins=[0,0.25,0.5,1,2,4,8,16,1e9]
        def binmean(k,a,f):
            i=np.searchsorted(bins,a,side='right')-1; sel=(m==k)&(area>=bins[i])&(area<bins[i+1])&(off==f)
            return E[sel].mean(0) if sel.sum()>3 else E[(m==k)&(off==f)].mean(0)
        def key(P): return tuple(sorted(tuple(round(P[3*k+q],1) for q in range(3)) for k in range(3)))
        lk={}
        for ti,(a,b,pos,ua,ub) in enumerate(T):
            lk.setdefault(key(pos[3:]),[]).append((tuple(round(x,2)+0.0 for x in pos[:3]),ti))
        s.map={}
        for t in base.T:
            k=key(t['P']); n=tuple(round(x,2)+0.0 for x in t['N']); c=lk.get(k,[])
            hit=[ti for nn,ti in c if nn==n] or ([c[0][1]] if len(c)==1 else [])
            if hit: s.map[(t['vol'],t['mat'])+t['id']]=hit[0]
        s.E=E; s.off=off; s.on_=np.array([binmean(m[i],area[i],False) for i in range(len(rows))]); s.off_=np.array([binmean(m[i],area[i],True) for i in range(len(rows))])
        s.tot=E.sum(0)
    def score(s,flags):
        tot=s.tot.copy()
        for idn,at in flags.items():
            ti=s.map.get(idn)
            if ti is None: continue
            if at and s.off[ti]: tot+=s.on_[ti]-s.E[ti]
            elif not at and not s.off[ti]: tot+=(np.maximum(s.off_[ti],s.E[ti]) if os.environ.get('CONS') else s.off_[ti])-s.E[ti]
        return float(np.sqrt(tot/s.N).mean())
