# greedy chart-sequence repair: at each first mismatch, try all single moves of the triangles involved (and their neighbours)
import sys,copy,time,pickle,os; sys.path.insert(0,'tools')
from fsim2 import *; from init2 import retail_state
import rep, fastnb
import warnings; warnings.filterwarnings('ignore')
mats=set((int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')); budget=float(sys.argv[2]); out=sys.argv[3]
init=sys.argv[4] if len(sys.argv)>4 else 'retail'
VOLS=[int(v) for v in (sys.argv[5].split(',') if len(sys.argv)>5 else ['2','3'])]
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); nb=fastnb.install(b)
RET={v:[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%v,'rb'))] for v in (2,3)}
RSET={v:set(RET[v]) for v in RET}
st=dict(b.state)
if init=='retail':
    for vm in mats:
        if vm[0] in (2,3):
            r=retail_state(b,vm[0],vm[1])
            if r: st[vm]=r
elif init!='base': st.update(pickle.load(open(init,'rb')))
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
V3=None
def v3sig(T,E): return [frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,3)]
def score(st):
    global V3
    T=b.build(st); E=rep.neighbours(T); det={}
    sig=v3sig(T,E)
    if V3 is None: V3=sig
    if sig!=V3: return (-1,-1),{v:(0,0,[]) for v in VOLS}
    for v in VOLS:
        ch=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,v)]
        k=0
        while k<len(ch) and k<len(RET[v]) and ch[k]==RET[v][k]: k+=1
        m=sum(1 for c in ch if c in RSET[v]); det[v]=(k,m,ch)
    return (sum(det[v][0] for v in VOLS),sum(det[v][1] for v in VOLS)),det
def moves(st,vm,t):
    s0=st[vm]; F=s0['F']; B=s0['B']
    if t not in F: return
    for j in range(len(F)):
        if F[j]==t: continue
        s=copy.deepcopy(s0); s['F'].remove(t); s['F'].insert(j,t); yield ('F',vm,t,j),s
    if B:
        for c in range(3):
            if s0.get('form',{}).get(t,0)==c: continue
            s=copy.deepcopy(s0); s.setdefault('form',{})[t]=c
            if c==0: del s['form'][t]
            yield ('form',vm,t,c),s
        bi=[i for i,x in enumerate(B) if x[0]==t][0]
        for j in range(len(B)):
            if j==bi: continue
            s=copy.deepcopy(s0); x=s['B'].pop(bi); s['B'].insert(j,x); yield ('B',vm,t,j),s
        for r in range(3):
            if B[bi][1]==r: continue
            s=copy.deepcopy(s0); s['B'][bi]=(t,r); yield ('rot',vm,t,r),s
cur,det=score(st); print('start',cur,{v:det[v][0] for v in VOLS},flush=True)
t0=time.time(); step=0
while time.time()-t0<budget:
    inv=set()
    for v in VOLS:
        k=det[v][0]
        if k<len(RET[v]): inv|=set(RET[v][k])
        if k<len(det[v][2]): inv|=set(det[v][2][k])
    keys=set((m,t) for m,t,_ in inv)
    # neighbours of involved
    ext=set()
    for v in VOLS:
        for m,t,sd in inv:
            for g in nb.cand.get((v,m,t,sd=='b'),()): ext.add((g[1],g[2]))
    found=None
    for pool in (keys,ext-keys):
        best=cur; bm=None
        for m,t in sorted(pool):
            vm=[x for x in mats if x[1]==m and x[0] in VOLS]
            if not vm: continue
            vm=vm[0]
            for mv,s in moves(st,vm,t):
                st2=dict(st); st2[vm]=s; sc,_=score(st2)
                if sc>best: best=sc; bm=(mv,st2)
            if time.time()-t0>budget: break
        if bm: found=bm; break
    if not found: print('stuck',cur,{v:det[v][0] for v in VOLS},flush=True); break
    st=found[1]; cur,det=score(st); step+=1
    print('step',step,found[0],cur,{v:det[v][0] for v in VOLS},round(time.time()-t0),flush=True)
    pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out+'.pkl','wb')); pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out+'_%02d.pkl'%step,'wb'))
pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out+'.pkl','wb'))
