# rcon.py vol out.pkl minutes [init.pkl..]: constructive replay of retail's chart sequence for one volume, checked by the
# full simulator at every step. The order of each section (material fronts / material backs) is: the placed charts'
# triangles of that section (chart by chart, seed first), then the rest in the starting order. A chart is added when
# the simulator then has one more leading chart at retail's texels. Other volumes must not lose.
import sys,os,copy,pickle,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep,warnings; warnings.filterwarnings('ignore')
from rorder import load,retail_groups,placement
from numpy.lib.stride_tricks import sliding_window_view as swv
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); NB=fastnb.install(b)
V=int(sys.argv[1]); out=sys.argv[2]; budget=float(sys.argv[3])*60; T0=time.time()
st0=dict(b.state)
for p in sys.argv[4:]: st0.update(pickle.load(open(p,'rb')))
VOLS=tuple(sorted(PAGE)); W,H=PAGE[V]
r0,_=evaluate(b,b.build(st0),VOLS)
mats=[m for (v,m) in b.mats if v==V]
TURN=set()
if os.environ.get('TURN'): TURN=pickle.load(open(os.environ['TURN'],'rb'))
def sec(x): return (mats.index(x[0]),0 if x[2]==((x[0],x[1]) in TURN) else 1)       # x = (mat, t, back); turned fronts swap sides
RV=load('committed/pkp.csv',V); vt=[t for t in b.T if t['vol']==V]
RC=[]
for g in retail_groups(RV):
    g=sorted(g); rows=[RV[i] for i in g]; (u,v,_,_),w,h=placement(rows,0.6)
    mem=[(vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in g]
    RC.append(dict(mem=mem,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),k=min(sec(x) for x in mem)))
print('retail charts',len(RC),flush=True)
# starting order per section
start={}
for m in mats:
    s=st0[(V,m)]; start[(mats.index(m),0)]=[(m,t,(m,t) in TURN) for t in s['F']]; start[(mats.index(m),1)]=[(m,t,(m,t) not in TURN) for t,r in s['B']]
rot={(m,t):r for m in mats for t,r in st0[(V,m)]['B']}
LATE=set(); ROTG={}; FPERM=[]
def mkstate(seq,late=(),rots=None,fperm=()):
    rr=dict(rot); rr.update(ROTG); rr.update(rots or {})
    pl={k:[] for k in start}; used=set()
    for ent in seq:
        c,s=ent[0],ent[1]; ex=ent[2] if len(ent)>2 else []; mo=ent[3] if len(ent)>3 else None
        xs=[s]+([] if mo=='stay' else list(mo) if mo else [x for x in c['mem'] if x!=s])+list(ex)
        for x in xs:
            if x in used: continue
            pl[sec(x)].append(x); used.add(x)
    late=set(late)|LATE
    new={}
    for m in mats:
        i=mats.index(m); s=dict(st0[(V,m)])
        F=pl[(i,0)]+[x for x in start[(i,0)] if x not in used and x not in late]+[x for x in start[(i,0)] if x not in used and x in late]
        B=pl[(i,1)]+[x for x in start[(i,1)] if x not in used and x not in late]+[x for x in start[(i,1)] if x not in used and x in late]
        s['F']=[x[1] for x in F]; s['B']=[(x[1],rr[(m,x[1])]) for x in B]
        for (pm,old_,new_) in list(FPERM)+list(fperm):
            if pm!=m: continue
            Fl=s['F']; ps=sorted(Fl.index(t) for t in old_)
            for p_,t in zip(ps,new_): Fl[p_]=t
        fm={t:1 for (mm,t) in TURN if mm==m}
        if fm: s['form']=fm
        new[(V,m)]=s
    return new
def ev(seq,late=(),rots=None,fperm=()):
    st=dict(st0); st.update(mkstate(seq,late,rots,fperm)); T=b.build(st); r,d=evaluate(b,T,(V,))
    if r[V]<0: return -1,r[V],st
    first,ch,per=d[V]; f=len(ch)
    for n in range(len(ch)):
        if not per[n]: f=n; break
        if n<len(seq) and set((T[i]['mat'],T[i]['id'][0],T[i]['id'][1]) for i in ch[n])!=set(seq[n][0]['mem']): f=n; break
    return f,r[V],st
GSEQ=None
if os.environ.get('SEQ'):
    gm=pickle.load(open(os.environ['SEQ'],'rb')); byf={tuple(c['mem']):k for k,c in enumerate(RC)}
    GSEQ=[byf[tuple(m)] for m in gm]
seq=[]; placed=set(); Top=np.zeros(W,dtype=np.int64)
curk=(0,0); left=list(range(len(RC)))
if os.environ.get('RESUME'):
    byf={tuple(c['mem']):k for k,c in enumerate(RC)}
    for e in pickle.load(open(os.environ['RESUME'],'rb')):
        k=byf[tuple(e[0])]; c=RC[k]; seq.append((c,)+tuple(e[1:])); left.remove(k); curk=c['k']; Top[c['U']:c['U']+c['w']]=c['V']+c['h']
    for e in pickle.load(open(os.environ['RESUME'],'rb')):
        pass
    if os.path.exists(os.environ['RESUME']+'.late'): LATE.update(pickle.load(open(os.environ['RESUME']+'.late','rb')))
    if os.path.exists(os.environ['RESUME']+'.rot'): ROTG.update(pickle.load(open(os.environ['RESUME']+'.rot','rb')))
    if os.path.exists(os.environ['RESUME']+'.fperm'): FPERM.extend(pickle.load(open(os.environ['RESUME']+'.fperm','rb')))
f,cnt,st=ev(seq); print('start first-off',f,'count',cnt,'resumed',len(seq),flush=True)
while left and time.time()-T0<budget:
    cache={}; cands=[]
    for k in left:
        c=RC[k]
        if c['k']<curk: continue
        if c['w'] not in cache: m=swv(Top,c['w']).max(1); x=int(np.argmin(m)); cache[c['w']]=(x,int(m[x]))
        if cache[c['w']]==(c['U'],c['V']): cands.append(k)
    best=None
    if GSEQ is not None: cands.sort(key=lambda k:(GSEQ.index(k) if k in GSEQ else 10**6,RC[k]['k']))
    else: cands.sort(key=lambda k:RC[k]['k'])
    for k in cands:
        c=RC[k]
        for s in [x for x in c['mem'] if sec(x)==c['k']]:
            for mo in ('stay',None):
                f2,cnt2,st2=ev(seq+[(c,s,[],mo)])
                if f2>=len(seq)+1 and (best is None or (f2,cnt2)>best[0]): best=((f2,cnt2),k,s,st2,[],mo); break
            if best and best[0][0]>=len(seq)+1: break
        if best: break
    if best is None:
        # fallbacks: for nearby unplaced triangles choose each one's spot among: where it is (tail), right after the new
        # chart's members ('after'), or the end of its section ('late'); combos of 1, 2, then 3 changes
        import itertools
        usedx=set(x for ent in seq for x in ent[0]['mem'])
        for k in cands:
            c=RC[k]; n1=[]
            for x in c['mem']:
                for y in sorted(NB.cand.get((V,x[0],x[1],x[2]),())):
                    if y[0]!=V: continue
                    y=(y[1],y[2],y[3])
                    if y[0] and (V,)+y and y not in usedx and y not in c['mem'] and y not in n1 and (V,y[0]) in st0: n1.append(y)
            n2=[]
            for y in n1:
                for z in sorted(NB.cand.get((V,)+y,())):
                    if z[0]!=V: continue
                    z=(z[1],z[2],z[3])
                    if z not in usedx and z not in c['mem'] and z not in n1 and z not in n2 and (V,z[0]) in st0: n2.append(z)
            # focus: triangles our flood adds to / leaves out of the chart, and their neighbours, first
            foc=[]
            try:
                st3=dict(st0); st3.update(mkstate(seq+[(c,[x for x in c['mem'] if sec(x)==c['k']][0],[],'stay')])); T3=b.build(st3)
                E3=rep.neighbours(T3); ch3=rep.charts(T3,E3,V)
                ours=set((T3[i]['mat'],T3[i]['id'][0],T3[i]['id'][1]) for i in ch3[len(seq)])
                bad=sorted((ours^set(c['mem'])))
                for y in bad:
                    if y not in foc and y not in usedx: foc.append(y)
                for y in bad:
                    for z in sorted(NB.cand.get((V,)+y,())):
                        if z[0]!=V: continue
                        z=(z[1],z[2],z[3])
                        if z not in foc and z not in usedx: foc.append(z)
            except Exception as ex_: print('focus err',ex_)
            near=[y for y in foc if y not in c['mem'] or True]
            near=(near+[y for y in n1+n2 if y not in near])[:int(os.environ.get('NEAR','8'))]
            near=[y for y in near if y not in c['mem']] + [y for y in near if y in c['mem']]
            seeds=[x for x in c['mem'] if sec(x)==c['k']]
            # member order variants first: one member moved to just after the seed, then two
            for s in seeds:
                oth=[x for x in c['mem'] if x!=s]
                vars_=[[x]+[y for y in oth if y!=x] for x in oth]+[list(reversed(oth))]
                vars_+=[[x,y]+[z for z in oth if z not in (x,y)] for x in oth for y in oth if x!=y][:60]
                for mo in vars_:
                    f2,cnt2,st2=ev(seq+[(c,s,[],mo)])
                    if f2>=len(seq)+1:
                        best=((f2,cnt2),k,s,st2,[],mo); print(' fallback member order',mo[:3],'seed',s,flush=True); break
                    if time.time()-T0>budget: break
                if best: break
            if best: break
            # pasm-front order: permute the positions of the fronts of the chart's members (and nearby ones) in F
            fr=[]
            for x in list(c['mem'])+list(near):
                if (x[0],x[1]) not in [(q[0],q[1]) for q in fr] and (V,x[0]) in st0 and x[1] in st0[(V,x[0])]['F']: fr.append(x)
            for m_ in sorted(set(x[0] for x in fr)):
                ts=[x[1] for x in fr if x[0]==m_][:5]
                if len(ts)<2: continue
                for pm_ in itertools.permutations(ts):
                    if list(pm_)==ts: continue
                    fp=[(m_,tuple(ts),tuple(pm_))]
                    for s,mo in [(s,mo) for s in seeds for mo in ('stay',None)]:
                        f2,cnt2,st2=ev(seq+[(c,s,[],mo)],fperm=fp)
                        if f2>=len(seq)+1:
                            best=((f2,cnt2),k,s,st2,[],mo); FPERM.extend(fp); print(' fallback front order',fp,flush=True); break
                    if best or time.time()-T0>budget: break
                if best: break
            if best: break
            # back rotations ("t.r" in the backs line) of the chart's backs and nearby backs: singles, then pairs
            bk=[x for x in c['mem'] if sec(x)[1]==1]+[y for y in near if sec(y)[1]==1 and y not in c['mem']]
            bk=[x for x in bk if (x[0],x[1]) in rot]
            opts=[{(x[0],x[1]):r} for x in bk for r in (1,2) if r!=rot[(x[0],x[1])]]
            opts+=[dict(list(a.items())+list(b_.items())) for i_,a in enumerate(opts) for b_ in opts[i_+1:] if set(a)!=set(b_)][:60]
            for ro in opts:
                for s,mo in [(s,mo) for s in seeds for mo in ('stay',None)]:
                    f2,cnt2,st2=ev(seq+[(c,s,[],mo)],rots=ro)
                    if f2>=len(seq)+1:
                        best=((f2,cnt2),k,s,st2,[],mo); ROTG.update(ro); print(' fallback rotation',ro,flush=True); break
                if best or time.time()-T0>budget: break
            if best: break
            for nch in (1,2,3):
                for ys in itertools.combinations(near,nch):
                    for kinds in itertools.product(('after','late'),repeat=nch):
                        aft=[y for y,kd in zip(ys,kinds) if kd=='after']; lt=[y for y,kd in zip(ys,kinds) if kd=='late']
                        for s,mo in [(s,mo) for s in seeds for mo in ('stay',None)]:
                            f2,cnt2,st2=ev(seq+[(c,s,aft,mo)],late=lt)
                            if f2>=len(seq)+1:
                                best=((f2,cnt2),k,s,st2,aft,mo); LATE.update(lt)
                                print(' fallback after',aft,'late',lt,'for',c['mem'][:3],flush=True); break
                        if best or time.time()-T0>budget: break
                    if best or time.time()-T0>budget: break
                if best or time.time()-T0>budget: break
            if best: break
    if best is None:
        print('stuck at chart',len(seq),'cands',[(RC[k]['mem'][:3],RC[k]['U'],RC[k]['V']) for k in cands],flush=True); break
    if len(best)==6: (f2,cnt2),k,s,st2,ex,mo=best; c=RC[k]; seq.append((c,s,ex,mo))
    elif len(best)==5: (f2,cnt2),k,s,st2,ex=best; c=RC[k]; seq.append((c,s,ex))
    else: (f2,cnt2),k,s,st2=best; c=RC[k]; seq.append((c,s))
    left.remove(k); curk=c['k']
    Top[c['U']:c['U']+c['w']]=c['V']+c['h']
    if len(seq)%10==0 or not left: print('placed',len(seq),'first-off',f2,'count',cnt2,round(time.time()-T0),flush=True)
    pickle.dump([(e[0]['mem'],)+tuple(e[1:]) for e in seq],open(out+'.seq','wb')); pickle.dump(LATE,open(out+'.seq.late','wb')); pickle.dump(ROTG,open(out+'.seq.rot','wb')); pickle.dump(FPERM,open(out+'.seq.fperm','wb'))
st=dict(st0); st.update(mkstate(seq)); r,_=evaluate(b,b.build(st),VOLS)
lost=[q for q in VOLS if r[q]<r0[q]]
print('END placed',len(seq),'of',len(RC),'vol',r[V],'all',sum(r.values()),'lost',lost,{q:r[q] for q in lost})
pickle.dump({k:x for k,x in st.items() if k[0]==V},open(out,'wb'))
pickle.dump([(e[0]['mem'],)+tuple(e[1:]) for e in seq],open(out+'.seq','wb')); pickle.dump(LATE,open(out+'.seq.late','wb')); pickle.dump(ROTG,open(out+'.seq.rot','wb')); pickle.dump(FPERM,open(out+'.seq.fperm','wb'))
