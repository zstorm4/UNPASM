# fromb.py cand_dir vol: state of a built candidate read back from its pkx.csv (rows matched to base triangles by exact
# ordered corners), compared with the candidate's state.pkl; writes cand_dir/built_state.pkl and prints the sim of both
import sys,pickle,csv,collections; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; D=sys.argv[1]; V=int(sys.argv[2])
st=dict(b.state); st.update(pickle.load(open(D+'/state.pkl','rb')))
key=lambda P: tuple(round(x,2) for x in P)
idx=collections.defaultdict(list)
for (v,m,t),f in b.front.items():
    if v==V: idx[(m,key(f['P']))].append(t)
    # turned variant
TT=b.build(st)
for t in TT:
    if t['vol']==V and not t['back'] and t['id'][1]: idx[(t['mat'],key(t['P']))].append(('turn',t['id'][0]))
R=[r for r in csv.DictReader(open(D+'/pkx.csv')) if r['vol']==str(V) and r['back']=='0']; R.sort(key=lambda r:int(r['i']))
newF=collections.defaultdict(list); miss=0
for r in R:
    P=[float(r[c+str(j)]) for j in range(3) for c in 'xyz']; l=idx.get((r['material'],key(P)))
    if not l: miss+=1; continue
    x=l[0]; newF[r['material']].append(x[1] if isinstance(x,tuple) else x)
print('miss',miss)
bs={}
for m,F in newF.items():
    s0=st[(V,m)]
    if sorted(F)!=sorted(s0['F']): print('mat',m,'mismatch',len(F),len(s0['F'])); continue
    if F!=s0['F']:
        s=dict(s0,F=F)
        if s0['B'] and not s0.get('exp'): s['B']=[(t,0) for t in F]
        bs[(V,m)]=s; print('mat',m,'differs at',sum(1 for a,c in zip(F,s0['F']) if a!=c))
st2=dict(st); st2.update(bs)
r1,_,_=e.evaluate(st,[V],strict=False); r2,_,_=e.evaluate(st2,[V],strict=False); print('sim state',r1,'sim built',r2)
pickle.dump(bs,open(D+'/built_fix.pkl','wb'))
