# state (s7 rows+rot) -> data file: new "#! order" lines (+ "#! apetris -turn/-flip" pairs for rotations)
# usage: w7.py state.pkl|base out_data.txt [vols]
import sys,pickle,collections,struct,math; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
D='/home/user/work/we07/swarm/agentC/'
SRC='/home/user/src/data/Worlds/we07multi07.txt'
def f32v(x): return struct.unpack('f',struct.pack('f',x))[0]
def rnd(x):
    r=round(x)
    if r==0 and math.copysign(1.0,x)<0 and x!=0: return '-0'
    return str(int(r))
def pk(x,y,z): return rnd(f32v(x)*1000.0)+','+rnd(f32v(y)*1000.0)+','+rnd(f32v(z)*1000.0)
def keys(a,b,c):
    s=sorted([a,b,c]); key='|'.join(s); L=[a,b,c]; k=min(range(3),key=lambda i:L[i]); return key,'|'.join(L[(k+i)%3] for i in range(3))
w=pickle.load(open(D+'w_base.pkl','rb'))
cid={}
for ln in open('/home/user/work/we07/sim/cids.txt'):
    i,k,wd=ln.split(); cid[i]=(k,wd)
lines=open(SRC).read().split('\n')
oi=[n for n,l in enumerate(lines) if l.startswith('#! order ')]
slots=[]
for n in oi:
    for tok in lines[n].split()[2:]:
        a,_,c=tok.partition('+'); c=int(c) if c else 1; p=a.split('.')
        for k in range(c): slots.append('.'.join(p[:3]+[str(int(p[3])+k)]))
bykw=collections.defaultdict(list)
for s,c in enumerate(slots):
    if c in cid: bykw[cid[c]].append(s)
rowslot={}
for i in range(w.n):
    P=[pk(*[float(x) for x in w.P[i,3*c:3*c+3]]) for c in range(3)]
    q=bykw.get(keys(*P))
    if q: rowslot[i]=q.pop(0)
UNMATCHED=set(range(w.n))-set(rowslot)
if __name__=='__main__':
    st=base_state(w) if sys.argv[1]=='base' else pickle.load(open(sys.argv[1],'rb'))
    vols=set(int(x) for x in sys.argv[3].split(',')) if len(sys.argv)>3 else set(range(7))
    print('rows',w.n,'unmatched',len(UNMATCHED))
    new=list(slots); nmov=0; ap=[]
    byvol=collections.defaultdict(list)
    for (v,seg,m),ts in st:
        if v not in vols: continue
        for q,(row,r) in enumerate(ts):
            if row in rowslot: byvol[v].append(rowslot[row])
            elif q!=[e[0] for e in base_state(w)[[k for k,_ in base_state(w)].index((v,seg,m))][1]].index(row): raise SystemExit('unmatched row moved %d'%row)
            if r: ap.append((row,r))
    for v,seq in byvol.items():
        for s,src in zip(sorted(seq),seq):
            if s!=src: nmov+=1
            new[s]=slots[src]
    toks=[]; i=0
    while i<len(new):
        a=new[i].split('.'); n=1
        while i+n<len(new):
            b=new[i+n].split('.')
            if b[:3]==a[:3] and int(b[3])==int(a[3])+n: n+=1
            else: break
        toks.append(new[i]+('+%d'%n if n>1 else '')); i+=n
    out=[]; cur=''
    for t in toks:
        if len(cur)+len(t)+1>4000: out.append('#! order'+cur); cur=''
        cur+=' '+t
    if cur: out.append('#! order'+cur)
    PRE=pickle.load(open(D+'premap.pkl','rb'))
    grp=collections.defaultdict(list)
    for row,r in ap:
        pv,pm,pt,off=PRE[row]; assert off==0
        grp[(pv,pm,r)].append(pt)
    apl=[]
    for (pv,pm,r),L in sorted(grp.items()):
        lst=','.join(str(x) for x in sorted(L))
        a,b=('-turn','-flip') if r==1 else ('-flip','-turn')
        apl+=['#! apetris %s vol%02d %d %s'%(a,pv,pm,lst),'#! apetris %s vol%02d %d %s'%(b,pv,pm,lst)]
    res=lines[:oi[0]]+out+[l for n,l in enumerate(lines[oi[0]:],oi[0]) if n not in oi]
    # apetris lines after the last order line block
    last=max(n for n,l in enumerate(res) if l.startswith('#! order'))
    res=res[:last+1]+apl+res[last+1:]
    open(sys.argv[2],'w').write('\n'.join(res)); print('slots changed',nmov,'order lines',len(oi),'->',len(out),'apetris',len(apl))
