# my/autoperm.py out.pkl state..: block of labels at the frontier (current seed, cand groups' members in the seed material, up to 6),
# every order tried as a block at the first block label's place; keeps the best (first off, count)
import sys,pickle,itertools;sys.path.insert(0,'my')
exec(open('my/linkfix.py').read().split("cur,d,T=sc(st); print('start'")[0].replace("out=sys.argv[1]; rounds=int(sys.argv[2])","out=sys.argv[1]").replace("load(*sys.argv[3:])","load(*sys.argv[2:])"))
cur,d,T=sc(st); print('start',cur,flush=True); best=(cur,None)
f,ch,per=d[V]
idx={L(T,i):i for i,t in enumerate(T) if t['vol']==V and not t['id'][1]}
taken=set(L(T,i) for k in range(f) for i in ch[k])
Top=np.zeros(W,dtype=np.int64)
for k in range(f):
    w,h=box(T,ch[k]); m=swv(Top,w).max(1); x=int(np.argmin(m)); Top[x:x+w]=int(m[x])+h
sd=L(T,ch[f][0]); M0=sd.split(':')[0]
blk=[int(sd.split(':')[1])]
cg=[]
for g in G:
    if g['lab']&taken or not g['lab']: continue
    mem=[idx[x] for x in g['lab'] if x in idx]
    if len(mem)!=len(g['lab']): continue
    w,h=box(T,sorted(mem)); m=swv(Top,w).max(1); x=int(np.argmin(m)); y=int(m[x])
    if (x,y)==(g['U'],g['V']): cg.append(sorted(g['lab'],key=lambda s:idx[s]))
mine=sorted(set(L(T,i) for i in ch[f] if L(T,i).split(':')[0]==M0),key=lambda s:idx[s])
for grp in [mine]+cg:
    for s in grp:
        if s.split(':')[0]==M0 and int(s.split(':')[1]) not in blk and len(blk)<6: blk.append(int(s.split(':')[1]))
F=list(st[(V,M0)]['F']); first=min(F.index(x) for x in blk)
rest=[x for x in F if x not in blk]; q=first
print('chart',f,'block',M0,blk,flush=True)
for p in itertools.permutations(blk):
    nF=rest[:q]+list(p)+rest[q:]
    s2=dict(st); n=dict(st[(V,M0)],F=canon.canonF(b,V,M0,nF))
    if n['B'] and not n.get('exp'): n['B']=[(t,0) for t in n['F']]
    s2[(V,M0)]=n; v,dd,TT=sc(s2)
    if v>best[0]: best=(v,s2); print(v,p,flush=True)
pickle.dump({k:x for k,x in (best[1] or st).items() if x is not b.state[k]},open(out,'wb'))
print('END',best[0])
