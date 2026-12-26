# fixleft.py vol out.pkl statefiles: frontier charts made of leftovers (members of retail groups already formed): try each
# leftover at positions next to each mate of its retail group (before/after), keep the best (first, count); repeat.
import sys,os,pickle,copy,collections; sys.path.insert(0,'tools')
from eng import *
V=int(sys.argv[1]); out=sys.argv[2]
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
S,C=pickle.load(open('tools/rseq_v%d.pkl'%V,'rb')); vt=[t for t in b.T if t['vol']==V]
grp={}
for c in C:
    l=[(vt[i]['mat'],vt[i]['id'][0]) for i in c['g']]
    for x in l: grp[x]=l
import canon
def sc(s):
    s=canon.canon(b,s)
    r,d,T=e.evaluate(s,(V,),strict=False); f=d[V][0]; return (f if f is not None else 10**6,r[V]),d,T
cur,d,T=sc(st); print('start',cur,flush=True)
for rnd in range(int(os.environ.get('R','8'))):
    f,ch,per=d[V]; best=(cur,None)
    for k in range(f,min(f+6,len(ch))):
        for i in ch[k]:
            m,x=T[i]['mat'],T[i]['id'][0]
            if T[i]['id'][1]: continue
            mates=[y for (mm,y) in grp.get((m,x),[]) if mm==m and y!=x]
            mates+=[g[2] for g in e.nb.cand.get(fastnb.gid(T[i]),()) if g[0]==V and g[1]==m and not g[3]]
            mates=list(dict.fromkeys(mates))
            F=list(st[(V,m)]['F'])
            for y in mates:
                for off in (0,1):
                    nF=[z for z in F if z!=x]; q=nF.index(y)+off; nF=nF[:q]+[x]+nF[q:]
                    s2=dict(st); s2[(V,m)]=dict(st[(V,m)],F=nF); v,dd,TT=sc(s2)
                    if v>best[0]: best=(v,(s2,dd,TT))
        if best[1] is not None and best[0][0]>f: break
    if best[1] is None: print('stuck',cur); break
    cur=best[0]; st,d,T=best[1]; print('rnd',rnd,cur,flush=True)
pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb')); print('END',cur)
