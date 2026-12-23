# canon.py: put geometric twin fronts (same corner set) of each material in base order at the positions they occupy,
# as the writer + lmtools build does (tokens of duplicate twins go out in base position order).
import collections,pickle,sys
_tw={}
def groups(b,v,m):
    k=(v,m)
    if k not in _tw:
        g=collections.defaultdict(list)
        for t in b.state[(v,m)]['F']:
            P=b.front[(v,m,t)]['P']; g[tuple(sorted(tuple(round(x,2) for x in P[3*c:3*c+3]) for c in range(3)))].append(t)
        _tw[k]={t:tuple(l) for l in g.values() if len(l)>1 for t in l}
    return _tw[k]
def canonF(b,v,m,F):
    tw=groups(b,v,m)
    if not tw: return F
    out=list(F); seen=set()
    for grp in set(tw.values()):
        pos=sorted(i for i,t in enumerate(F) if t in grp)
        for i,t in zip(pos,grp): out[i]=t      # grp is in base order
    return out
def canon(b,st):
    s2=dict(st)
    for (v,m),s in st.items():
        if s is b.state[(v,m)]: continue
        F=canonF(b,v,m,s['F'])
        if F!=s['F']:
            n=dict(s,F=F)
            if s['B'] and not s.get('exp'): n['B']=[(t,0) for t in F]
            s2[(v,m)]=n
    return s2
if __name__=='__main__':
    sys.path.insert(0,'tools'); from eng import *
    e=Eng(); b=e.b; st=dict(b.state)
    for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
    c=canon(b,st); V=int(sys.argv[1]); r,d,T=e.evaluate(c,[V],strict=False); print('canon',r,d[V][0])
    pickle.dump({k:x for k,x in c.items() if x is not b.state[k]},open('runs/canon.pkl','wb'))
