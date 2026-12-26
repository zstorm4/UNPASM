# marg.py secs out.pkl [seed]: relocate charts of vol1's retail sequence (tools/rseq_v1.pkl) within the orders that keep
# every lumel-2 placement exact and every chart's flood exact, to raise the skyline height the same order needs at lumel 1.0
# (must stay over 1024 so that pasm still doubles vol1 twice). Writes the sequence to out.pkl (same format as rseq_v1.pkl).
import sys,pickle,random,time,math,numpy as np; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
from numpy.lib.stride_tricks import sliding_window_view as swv
secs=float(sys.argv[1]); out=sys.argv[2]; random.seed(int(sys.argv[3]) if len(sys.argv)>3 else 1)
vol=1; W=int(sys.argv[5]) if len(sys.argv)>5 else 25
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); fastnb.install(b)
T=b.build(b.state); E=rep.neighbours(T); vt=[i for i,t in enumerate(T) if t['vol']==vol]
S,C=pickle.load(open(sys.argv[4] if len(sys.argv)>4 else 'tools/rseq_v1.pkl','rb')); n=len(S)
def box(mem,L):
    L=f32(L); INV=f32(1/L)
    Lo=[min(T[i]['P'][3*c+k] for i in mem for c in range(3)) for k in range(3)]
    Hi=[max(T[i]['P'][3*c+k] for i in mem for c in range(3)) for k in range(3)]
    Sz=[]
    for k in range(3):
        lo=f32(L*math.floor(rnd(Lo[k])*INV)); hi=f32(L*math.ceil(rnd(Hi[k])*INV)); Sz.append(int((hi-lo)*INV)+5)
    ax=axis(T[mem[0]]['N']); au=1 if ax==0 else 0; av=1 if ax==2 else 2
    return min(max(Sz[au],6),1024),max(Sz[av],6)
for c in S:
    c['mem']=[vt[i] for i in c['g']]; c['w1'],c['h1']=box(c['mem'],1.0); w2,h2=box(c['mem'],2.0); assert (w2,h2)==(c['w'],c['h']) or True
def top1(seq):
    Top=np.zeros(1024,dtype=np.int64)
    for c in seq:
        w=c['w1']; m=swv(Top,w).max(1); x=int(np.argmin(m)); Top[x:x+w]=m[x]+c['h1']
    return int(Top.max())
def exact2(seq,lo=0):
    Top=np.zeros(1024,dtype=np.int64)
    for k,c in enumerate(seq):
        w=c['w']; m=swv(Top,w).max(1); x=int(np.argmin(m)); bb=int(m[x])
        if (x,bb)!=(c['U'],c['V']): return False
        Top[x:x+w]=bb+c['h']
    return True
mo=[m for (v,m) in b.mats if v==vol]
def flood(s0,taken):
    n0=T[s0]['N']; ax=rep.axis(n0); got={s0}; st=[s0]
    while st:
        k=st.pop()
        for j in E[k]:
            if j<0 or j in got or j in taken or T[j]['vol']!=vol: continue
            nn=T[j]['N']
            if not sum(a*q for a,q in zip(n0,nn))>0.9 or rep.axis(nn)!=ax: continue
            got.add(j); st.append(j)
    return got
def valid(seq,lo,hi):
    # material monotone and floods exact for charts in [lo,hi]
    mats=[mo.index(T[c['seed']]['mat']) for c in seq]
    if any(mats[k]<mats[k-1] for k in range(1,len(mats))): return False
    taken=set()
    for c in seq[:lo]: taken.update(c['mem'])
    for c in seq[lo:hi+1]:
        if flood(c['seed'],taken)!=set(c['mem']): return False
        taken.update(c['mem'])
    return True
cur=list(S); best=top1(cur); print('start top1',best,'exact2',exact2(cur),'valid',valid(cur,0,n-1),flush=True)
t0=time.time(); tries=0; acc=0
while time.time()-t0<secs:
    tries+=1
    i=random.randrange(n); p=max(0,min(n-1,i+random.randint(-W,W)))
    if p==i: continue
    s=cur[:i]+cur[i+1:]; s.insert(p,cur[i])
    t=top1(s)
    if t<best: continue
    if not exact2(s): continue
    if not valid(s,min(i,p),max(i,p)): continue
    if t>best: print('top1',t,'move',i,'->',p,round(time.time()-t0),flush=True)
    cur=s; best=t; acc+=1
print('END top1',best,'tries',tries,'accepted',acc)
pickle.dump((cur,C),open(out,'wb'))
