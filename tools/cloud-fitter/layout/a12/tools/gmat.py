# gmat.py v:mat init.pkl|- seconds out : per-material greedy on its own chart subsequence (retail-order init for the mat)
import sys,copy,time,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import rep,fastnb,warnings; warnings.filterwarnings('ignore')
from init3 import rstate
v,mat=int(sys.argv[1].split(':')[0]),sys.argv[1].split(':')[1]; vm=(v,mat)
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); nb=fastnb.install(b)
st=dict(b.state)
if sys.argv[2]!='-': st.update(pickle.load(open(sys.argv[2],'rb')))
st[vm]=rstate(b,v,mat) if len(sys.argv)<6 else st[vm]; budget=float(sys.argv[3]); out=sys.argv[4]
RALL={w:[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%w,'rb'))] for w in (2,3)}
R=[c for c in RALL[v] if any(l[0]==mat for l in c)]; RS=set(R)
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
def score(st):
    T=b.build(st); E=rep.neighbours(T); other=0
    for w in (2,3):
        chs=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,w)]
        if w==v:
            ch=[c for c in chs if any(l[0]==mat for l in c)]
            k=0
            while k<len(ch) and k<len(R) and ch[k]==R[k]: k+=1
            m=sum(1 for c in ch if c in RS)
        rs=set(RALL[w]); other+=sum(1 for c in chs if c in rs and not any(l[0]==mat for l in c) )
    return (k,m),other,ch
def moves(s0,t):
    F=s0['F']
    for j in range(len(F)):
        if F[j]==t: continue
        s=copy.deepcopy(s0); s['F'].remove(t); s['F'].insert(j,t); yield ('F',t,j),s
cur,oth0,ch=score(st); print('start',cur,'other',oth0,flush=True); t0=time.time(); step=0
while time.time()-t0<budget and cur[0]<len(R):
    k=cur[0]; inv=set(x[1] for x in R[k])|(set(x[1] for x in ch[k]) if k<len(ch) else set())
    ext=set()
    for t in inv:
        for g in nb.cand.get((v,mat,t,False),()):
            if g[0]==v and g[1]==mat: ext.add(g[2])
    found=None
    for pool in (inv,ext-inv):
        best=(cur,oth0); bm=None
        for t in sorted(pool):
            for mv,s in moves(st[vm],t):
                st2=dict(st); st2[vm]=s; sc,oth,_=score(st2)
                if oth<oth0: continue
                if (sc,oth)>best: best=(sc,oth); bm=(mv,st2)
            if time.time()-t0>budget: break
        if bm: found=bm; break
    if not found: print('stuck',cur,flush=True); break
    st=found[1]; cur,oth,ch=score(st); oth0=max(oth0,oth); step+=1
    print('step',step,found[0],cur,'other',oth,round(time.time()-t0),flush=True)
    pickle.dump({vm:st[vm]},open(out+'.pkl','wb'))
pickle.dump({vm:st[vm]},open(out+'.pkl','wb')); print('END',cur,len(R))
