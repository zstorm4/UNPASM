import sys,csv,collections,subprocess,os,json,time
from concurrent.futures import ThreadPoolExecutor
VOL=sys.argv[1]; BUDGET=float(sys.argv[2]); START=sys.argv[3]; OUT=sys.argv[4]
FOLD={int(x) for x in sys.argv[5].split(',')}   # compiled folded materials
W=os.path.abspath('.')
src=open(START).read().split('\n')
li=[i for i,l in enumerate(src) if l.startswith('#! order %s.'%VOL)][0]
toks=[]
for t in src[li].split()[2:]:
    a=t.split('+'); v,m,c,i=a[0].split('.'); n=int(a[1]) if len(a)>1 else 1
    for k in range(n): toks.append('%s.%s.%s.%d'%(v,m,c,int(i)+k))
units=[]; k=0
while k<len(toks):
    m=int(toks[k].split('.')[1])
    if m in FOLD: units.append((m,toks[k]+' '+toks[k+1])); k+=2
    else: units.append((m,toks[k])); k+=1
BK={}  # source material -> list of [t,r]
for l in src:
    if l.startswith('#! backs vol%02d '%int(VOL)):
        a=l.split(); BK[int(a[3])]=[[int(x.split('.')[0]),int(x.split('.')[1]) if '.' in x else 0] for x in a[4].split(',')]
NF={}
def write(d,U,bk=None):
    bk=BK if bk is None else bk
    L=[l for l in src if not l.startswith('#! backs vol%02d '%int(VOL))]; L[li]='#! order '+' '.join(u[1] for u in U)
    j=L.index('#! turnfold')
    for m,items in bk.items(): L.insert(j+1,'#! backs vol%02d %d %s'%(int(VOL),m,','.join('%d.%d'%(t,r) if r else '%d'%t for t,r in items)))
    os.makedirs(d+'/store',exist_ok=True); open(d+'/store/we06multi06.txt','w').write('\n'.join(L))
def score(d):
    out=subprocess.run([W+'/pk.sh',d],capture_output=True,text=True).stdout.split()
    try: at=int(out[int(VOL)-1])
    except: return (-1,-1),None
    R=[r for r in csv.DictReader(open(d+'/pk.csv')) if r['vol']==VOL]
    ch=collections.OrderedDict()
    for r in R: ch.setdefault(int(r['chart']),[]).append(r)
    first=None; nok=0
    for c,l in ch.items():
        if all(all(abs(float(r['m'+q])-float(r[q]))<0.5 for q in ('u0','v0','u1','v1','u2','v2')) for r in l): nok+=1
        else: first=l; break
    return (nok,at),first
def ev(a):
    slot,U,bk=a; d='%s/g%s_%d'%(W,VOL,slot); write(d,U,bk); return score(d)
pool=ThreadPoolExecutor(3)
best,first=ev((0,units,BK)); print('start',best,flush=True); t0=time.time()
while time.time()-t0<BUDGET and first:
    mats=collections.Counter(int(r['material'])-1 for r in first)
    tri=[(int(r['material'])-1,int(r['triangle'])) for r in first if r['back']=='0']
    cands=[]
    for m,t in tri:
        pos=[k for k,u in enumerate(units) if u[0]==m]
        if t>=len(pos): continue
        p=pos[t]
        for q in range(max(0,t-12),min(len(pos),t+13)):
            if q==t: continue
            U=list(units); u=U.pop(p); U.insert(pos[q] if q<t else pos[q],u); cands.append(U)
    cands=[(U,BK) for U in cands]
    for r in first:
        sm=int(r['material']); m=sm-1; t=int(r['triangle']); nf=sum(1 for u in units if u[0]==m)
        isback = r['back']!='0' or (sm in BK and t>=nf)
        if not isback or m not in FOLD: continue
        items=BK.get(sm,[[k,0] for k in range(nf)]); b=(t-nf) if sm in BK else t
        if r['back']!='0': b=[k for k,(tt,rr) in enumerate(items) if tt==t][0]
        for q in range(max(0,b-10),min(len(items),b+11)):
            if q==b: continue
            it=[list(x) for x in items]; x=it.pop(b); it.insert(q,x); nb=dict(BK); nb[sm]=it; cands.append((units,nb))
        for rr in (0,1,2):
            if rr!=items[b][1]: it=[list(x) for x in items]; it[b][1]=rr; nb=dict(BK); nb[sm]=it; cands.append((units,nb))
    # block moves: all backs of the first chart together, all fronts together
    bl={}
    for r in first:
        sm=int(r['material']); m=sm-1; t=int(r['triangle']); nf=sum(1 for u in units if u[0]==m)
        if m not in FOLD: continue
        items=BK.get(sm,[[k,0] for k in range(nf)])
        if r['back']!='0': bl.setdefault(sm,[]).append([k for k,(tt,rr) in enumerate(items) if tt==t][0])
        elif sm in BK and t>=nf: bl.setdefault(sm,[]).append(t-nf)
    for sm,bs in bl.items():
        if len(bs)<2: continue
        items=BK.get(sm,[[k,0] for k in range(sum(1 for u in units if u[0]==sm-1))]); bs=sorted(bs)
        blk=[items[k] for k in bs]; rest=[x for k,x in enumerate(items) if k not in bs]
        for q in range(max(0,bs[0]-10),min(len(rest),bs[0]+11)+1):
            if q==bs[0]: continue
            it=[list(x) for x in rest[:q]+blk+rest[q:]]; nb=dict(BK); nb[sm]=it; cands.append((units,nb))
    fr=collections.defaultdict(list)
    for r in first:
        m=int(r['material'])-1; t=int(r['triangle']); nf=sum(1 for u in units if u[0]==m)
        if r['back']=='0' and t<nf: fr[m].append(t)
    for m,ts in fr.items():
        if len(ts)<2: continue
        pos=[k for k,u in enumerate(units) if u[0]==m]; ts=sorted(ts)
        blk=[units[pos[t]] for t in ts]; U0=[u for k,u in enumerate(units) if k not in {pos[t] for t in ts}]
        pos2=[k for k,u in enumerate(U0) if u[0]==m]
        for q in range(max(0,ts[0]-10),min(len(pos2),ts[0]+11)):
            if q==ts[0]: continue
            at=pos2[q] if q<len(pos2) else pos2[-1]+1
            cands.append((U0[:at]+blk+U0[at:],BK))
    if not cands: print('no candidates for',[(r['material'],r['triangle'],r['back']) for r in first]); break
    res=[]
    for b in range(0,len(cands),3):
        res+=list(pool.map(ev,[(k,U,bk) for k,(U,bk) in enumerate(cands[b:b+3])]))
    k=max(range(len(res)),key=lambda k:res[k][0])
    if res[k][0]<=best: print('stuck at',best,[(r['material'],r['triangle'],r['back']) for r in first],flush=True); break
    best=res[k][0]; units,BK=cands[k]; first=res[k][1]; print('step',best,round(time.time()-t0),flush=True)
    write(OUT,units)
write(OUT,units); print('FINAL',best)
