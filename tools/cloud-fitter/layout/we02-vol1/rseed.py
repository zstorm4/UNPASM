# rseed.py vol out.pkl iters [init.pkl..]: material orders from the retail chart sequence (tools/rseq_v<vol>.pkl, env SEQ),
# each chart's members in a row, its seed first: the member whose flood over our links (current order, triangles not yet
# taken) gives exactly retail's chart (else the closest). Repeats with the new links; keeps the best (first off, count).
import sys,os,pickle,copy; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from eng import *
V=int(sys.argv[1]); out=sys.argv[2]; K=int(sys.argv[3])
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[4:]: st.update(pickle.load(open(p,'rb')))
STRICT=os.environ.get('NOSTRICT')!='1'
S,C=pickle.load(open(os.environ.get('SEQ','tools/rseq_v%d.pkl'%V),'rb')); vt=[t for t in b.T if t['vol']==V]
RL=[[(vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in c['g']] for c in S]
def sc(s):
    r,d,T=e.evaluate(s,(V,),strict=STRICT)
    if r[V]<0: return (-1,r[V]),d,T,r
    f=d[V][0]; return (f if f is not None else 10**6,r[V]),d,T,r
cur,d,T,r=sc(st); best=(cur,dict(st)); print('start',cur,flush=True)
for it in range(K):
    T=b.build(st); E=e.allE(T); li={}
    for i,t in enumerate(T):
        if t['vol']==V: li[(t['mat'],t['id'][0],t['id'][1])]=i
    taken=set(); seqs={}
    def flood(s0,allow):
        n0=T[s0]['N']; ax=rep.axis(n0); got={s0}; stk=[s0]
        while stk:
            k=stk.pop()
            for j in E[k]:
                if j<0 or j in got or j in taken or T[j]['vol']!=V: continue
                n=T[j]['N']
                if not sum(a*q for a,q in zip(n0,n))>0.9 or rep.axis(n)!=ax: continue
                got.add(j); stk.append(j)
        return got
    nexact=0; nswap=0
    def bestseed(lab):
        mem=[li[x] for x in lab if x in li]; ms=set(mem); bestsd=None; bv=None
        for s0 in sorted(mem):
            f=flood(s0,ms)
            v=(f==ms, len(f&ms)-2*len(f-ms), -s0)
            if bv is None or v>bv: bv=v; bestsd=s0
        return bestsd,bv,mem,ms
    LA=int(os.environ.get('LOOK','0')); RLw=list(RL); k=0; SW=[]
    while k<len(RLw):
        lab=RLw[k]
        bestsd,bv,mem,ms=bestseed(lab)
        if not bv[0] and LA:
            for j in range(k+1,min(k+1+LA,len(RLw))):
                sj,vj,memj,msj=bestseed(RLw[j])
                if not vj[0]: continue
                taken|=msj; sk,vk,_,_=bestseed(lab); taken-=msj
                if vk[0]:
                    RLw.insert(k,RLw.pop(j)); nswap+=1; SW.append((k,j)); break
            lab=RLw[k]; bestsd,bv,mem,ms=bestseed(lab)
        k+=1
        nexact+=bv[0]
        order=[bestsd]+[i for i in sorted(mem) if i!=bestsd]
        for i in order:
            t=T[i]; m=t['mat']
            if st[(V,m)].get('form',{}).get(t['id'][0]) or not t['id'][1] or not st[(V,m)]['B']:
                seqs.setdefault(m,[]).append(t['id'][0])
        taken|=ms
    new=dict(st)
    for (v,m),s0 in st.items():
        if v!=V or m not in seqs: continue
        seq=[]; [seq.append(x) for x in seqs[m] if x not in seq]
        seq+= [x for x in s0['F'] if x not in seq]
        if sorted(seq)!=sorted(s0['F']): print('mismatch',m); continue
        s=copy.deepcopy(s0); s['F']=seq
        if s0['B'] and not s0.get('exp'): s['B']=[(t,0) for t in seq]
        new[(v,m)]=s
    v,d,T2,r=sc(new); print('iter',it,'exact seeds',nexact,'of',len(RL),'swaps',nswap,SW[:8],'->',v,flush=True)
    st=new
    if v>best[0]: best=(v,dict(new))
print('best',best[0])
pickle.dump({k:x for k,x in best[1].items() if x is not b.state[k]},open(out,'wb'))
