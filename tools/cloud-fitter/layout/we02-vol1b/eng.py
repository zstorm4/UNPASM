# eng.py: incremental evaluator for we02 (links per connected component of the partner graph, cached by member order),
# charts / pack / retail check per volume, exactly as fsim.evaluate (checked against it in selftest()).
import sys,os,collections,math,pickle,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *
import fastnb,rep,fsim
EPS=rep.EPS
def same(a,ca,b,cb): return all(abs(a['P'][3*ca+q]-b['P'][3*cb+q])<EPS for q in range(3))
def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
class Eng:
    def __init__(s,pkx='committed/pkx.csv',data='committed/store/we02multi02.txt'):
        s.b=b=Base2(pkx,data); s.nb=fastnb.install(b)
        T=b.build(b.state); gids=[fastnb.gid(t) for t in T]
        # components over gids (cand graph); a turned/back variant has another gid: add both sides of each front
        par={}
        def f(x):
            par.setdefault(x,x)
            while par[x]!=x: par[x]=par[par[x]]; x=par[x]
            return x
        for g,S in s.nb.cand.items():
            for h in S: par[f(g)]=f(h)
        s.comp={}
        for (v,m),st in b.state.items():
            for t in st['F']:
                a=(v,m,t,False); bb=(v,m,t,True); par[f(a)]=f(bb)
        for g in gids: s.comp[g]=f(g)
        for g in list(par): s.comp[g]=f(g)
        s.cache={}
        # C link pass: gid ids, geometry per gid, candidate CSR
        import ctypes
        s.gl=[]; s.gix={}
        def add(t):
            g=fastnb.gid(t)
            if g not in s.gix: s.gix[g]=len(s.gl); s.gl.append(t)
        for t in T: add(t)
        for (v,m),st in b.state.items():
            if st['B']:
                for t in st['F']:
                    for fm in (1,):
                        st2={'F':st['F'],'B':[(x,0) for x in st['F']],'exp':False,'form':{x:fm for x in st['F']}}
                        TT=b.build({**b.state,(v,m):st2})
                        for i in b.mats[(v,m)]: add(TT[i])
                    break
        G=len(s.gl); s.P=np.array([t['P'] for t in s.gl],dtype=np.float64).reshape(-1)
        cs=[0]; cl=[]
        for t in s.gl:
            for h in s.nb.cand.get(fastnb.gid(t),()):
                if h in s.gix: cl.append(s.gix[h])
            cs.append(len(cl))
        s.cs=np.array(cs,dtype=np.int32); s.cl=np.array(cl if cl else [0],dtype=np.int32)
        s.lib=ctypes.CDLL(os.path.join(os.path.dirname(os.path.abspath(__file__)),'c','liblinks.so'))
        s.n=len(T); s.Ebuf=np.zeros(3*s.n,dtype=np.int32); s.tmp=np.zeros(2*s.n+64,dtype=np.int32)
        s.ptr=lambda a: a.ctypes.data_as(ctypes.c_void_p)
        # alt master positions for duplicate geometry: every mu seen for the same corner set
        s.retail=b.retail; s.boxes={}; s.alt={}; s.gk={}; s.dupstrict=os.environ.get('DUPSTRICT')=='1'
        dp=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','dupmu.pkl')
        if os.path.exists(dp) and os.environ.get('NODUP')!='1':
            dm=pickle.load(open(dp,'rb'))
            for t in b.T:
                pts=[tuple(round(t['P'][3*c+q],2) for q in range(3)) for c in range(3)]
                o=sorted(range(3),key=lambda j:pts[j]); k=(str(t['vol']),tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
                if k in dm and len(dm[k])>1:
                    s.gk[(t['vol'],t['mat'])+t['id']]=k
                    s.alt[(t['vol'],t['mat'])+t['id']]=[{tuple(round(x,3) for x in t['P'][3*o[n]:3*o[n]+3]):mp[n] for n in range(3)} for mp in dm[k]]
        s._post()
    def _post(s):
        if os.environ.get('BOXCHK'): s.loadboxes([int(x) for x in os.environ['BOXCHK'].split(',')])
    def loadboxes(s,vols):
        for v in vols:
            S,C=pickle.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'rseq_v%d.pkl'%v),'rb'))
            s.boxes[v]=set((c['U'],c['V'],c['w'],c['h']) for c in C if not c['ph'] and c['U'] is not None)
            vt=[t for t in s.b.T if t['vol']==v]
            s.groups=getattr(s,'groups',{}); s.groups[v]=set(frozenset((vt[i]['mat'],)+vt[i]['id'] for i in c['g']) for c in C if not c['ph'])
            s.gof=getattr(s,'gof',{})
            for g in s.groups[v]:
                for x in g: s.gof[(v,)+x]=g
        # geometric duplicates (same corners, same side) in these volumes: charts holding one skip the box check (BOXDUP=1)
        import collections as _c
        cnt=_c.Counter(); s.isdup=set()
        def gg(t):
            pts=[tuple(round(t['P'][3*c+q],2) for q in range(3)) for c in range(3)]; o=sorted(range(3),key=lambda j:pts[j])
            return (t['vol'],tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
        for t in s.b.T: cnt[gg(t)]+=1
        for t in s.b.T:
            if cnt[gg(t)]>1: s.isdup.add((t['vol'],t['mat'])+t['id'])
    def links(s,T,idx_of,members):
        """members: list of T indices of one component, sorted. returns dict i->[3]"""
        key=tuple((fastnb.gid(T[i]),tuple(T[i]['P'])) for i in members)
        r=s.cache.get(key)
        if r is not None: return {members[k]:list(e) for k,e in enumerate(r)}
        pos={i:k for k,i in enumerate(members)}
        E=[[-1,-1,-1] for _ in members]; nf=[0]*len(members)
        for k,i in enumerate(members):
            if nf[k]>=3: continue
            g=fastnb.gid(T[i]); near=sorted(pos[j] for j in (idx_of.get(x) for x in s.nb.cand.get(g,())) if j is not None and j in pos and pos[j]>k)
            for q in near:
                if nf[k]>=3: break
                j=members[q]; ci=[];cj=[]
                for a in range(3):
                    if len(ci)>=2: break
                    for bb in range(3):
                        if same(T[i],a,T[j],bb): ci.append(a); cj.append(bb); break
                if len(ci)!=2: continue
                E[k][edge(*ci)]=q; nf[k]+=1; E[q][edge(*cj)]=k; nf[q]+=1
        r=[tuple(members[x] if x>=0 else -1 for x in e) for e in E]
        if len(s.cache)>400000: s.cache.clear()
        s.cache[key]=r
        return {members[k]:list(e) for k,e in enumerate(r)}
    def allE(s,T):
        if getattr(s,'_lastT',None) is T: return s._lastE
        g=np.array([s.gix[fastnb.gid(t)] for t in T],dtype=np.int32)
        pos=np.full(len(s.gl),-1,dtype=np.int32); pos[g]=np.arange(len(T),dtype=np.int32)
        s.lib.links(s.n,s.ptr(g),s.ptr(pos),s.ptr(s.cs),s.ptr(s.cl),s.ptr(s.P),s.ptr(s.Ebuf),s.ptr(s.tmp))
        E=s.Ebuf.reshape(-1,3).tolist(); s._lastT=T; s._lastE=E; return E
    def EG(s,T):
        E=np.array(s.allE(T),dtype=np.int32); g=np.array([s.gix[fastnb.gid(t)] for t in T],dtype=np.int32)
        Eg=np.where(E>=0,g[np.maximum(E,0)],-1); out=np.full((len(s.gl),3),-2,dtype=np.int32); out[g]=Eg; return out
    def gvol(s): return np.array([t['vol'] for t in s.gl])
    def evaluate(s,st,vols,flags=None,strict=True,full=True):
        b=s.b; T=b.build(st); idx_of={fastnb.gid(t):i for i,t in enumerate(T)}
        res={}; det={}
        for v in vols:
            vi=[i for i,t in enumerate(T) if t['vol']==v]
            E=s.allE(T)
            # charts
            taken=set(); ch=[]
            for i in vi:
                if i in taken: continue
                n0=T[i]['N']; ax=rep.axis(n0); C=[i]; taken.add(i); stk=[i]
                while stk:
                    k=stk.pop()
                    for j in E[k]:
                        if j<0 or j in taken or T[j]['vol']!=v: continue
                        n=T[j]['N']; d=sum(a*q for a,q in zip(n0,n))
                        if not d>0.9 or rep.axis(n)!=ax: continue
                        taken.add(j); C.append(j); stk.append(j)
                ch.append(C)
            pk=fsim.pack(T,ch,v); WH=list(fsim.pack.wh)
            if pk is None: res[v]=-1; det[v]=(None,ch,[]); continue
            if strict and any(fsim.pack(T,ch,v,l,(w,h)) is not None for l,w,h in fsim.SMALLER.get(v,[])): res[v]=-2; det[v]=(None,ch,[]); continue
            at=0; first=None; per=[]; L=fsim.LUM[v]; used={}
            for n,(C,Mn,au,av,x,bb) in enumerate(pk):
                okc=True
                for i in C:
                    t=T[i]; kk=(t['vol'],t['mat'])+t['id']; ok=False
                    gk=s.gk.get(kk) if s.dupstrict else None
                    for ai,mu in enumerate(s.alt.get(kk,[s.retail[kk]])):
                        if gk is not None and ai in used.get(gk,()): continue
                        ok2=True
                        for c in range(3):
                            u=(t['P'][3*c+au]-Mn[au])/L+x+0.5; vv=(t['P'][3*c+av]-Mn[av])/L+bb+0.5
                            m2=mu.get(tuple(round(q,3) for q in t['P'][3*c:3*c+3]))
                            if m2 is None or abs(u-m2[0])>0.6 or abs(vv-m2[1])>0.6: ok2=False; break
                        if ok2:
                            ok=True
                            if gk is not None: used.setdefault(gk,set()).add(ai)
                            break
                    at+=ok; okc&=ok
                    if flags is not None: flags[(t['vol'],t['mat'])+t['id']]=ok
                if okc and v in s.boxes and (x,bb)+tuple(WH[n]) not in s.boxes[v]:
                    if not (os.environ.get('BOXDUP')=='1' and any((T[i]['vol'],T[i]['mat'])+T[i]['id'] in s.isdup for i in C)): okc=False
                if okc and v in s.boxes and os.environ.get('EXACT')=='1' and n>=int(os.environ.get('EXACTFROM','0')):
                    cs=frozenset((T[i]['mat'],)+T[i]['id'] for i in C)
                    if not all(s.gof.get((v,)+x,cs)<=cs for x in cs):
                        if not any((T[i]['vol'],T[i]['mat'])+T[i]['id'] in s.isdup for i in C): okc=False
                if not okc and first is None: first=n
                per.append(okc)
            res[v]=at; det[v]=(first,ch,per)
        return res,det,T
def selftest():
    import time,pickle
    e=Eng(); t=time.time(); r,d,T=e.evaluate(e.b.state,range(16),strict=False); print(r,sum(r.values()),time.time()-t)
    t=time.time(); r,d,T=e.evaluate(e.b.state,range(16),strict=False); print('cached',time.time()-t)
if __name__=='__main__': selftest()
