# my/insert.py out.pkl back state..: the chart at the frontier, if a whole retail group placed off its spot, is tried earlier:
# each valid seed of it moved before the seed of each of the last <back> charts of its material (both members as a block too)
import sys,pickle,itertools;sys.path.insert(0,'my')
exec(open('my/linkfix.py').read().split("cur,d,T=sc(st); print('start'")[0].replace("out=sys.argv[1]; rounds=int(sys.argv[2])","out=sys.argv[1]; back=int(sys.argv[2])"))
cur,d,T=sc(st); print('start',cur,flush=True); best=(cur,None)
f,ch,per=d[V]
idx={L(T,i):i for i,t in enumerate(T) if t['vol']==V and not t['id'][1]}
mine=[L(T,i) for i in ch[f]]; M0=mine[0].split(':')[0]
seeds=[s_ for s_ in mine if s_.split(':')[0]==M0 and all(sum(a*q for a,q in zip(T[idx[s_]]['N'],T[idx[w]]['N']))>0.9 for w in mine)]
print('chart',f,mine,'seeds',seeds,flush=True)
for k in range(f-1,max(-1,f-back-1),-1):
    sk=L(T,ch[k][0])
    if sk.split(':')[0]!=M0: continue
    for s_ in seeds:
        blk=[int(s_.split(':')[1])]+[int(x.split(':')[1]) for x in mine if x!=s_ and x.split(':')[0]==M0]
        for B in ([blk[0]],blk):
            F=[x for x in st[(V,M0)]['F'] if x not in B]; q=F.index(int(sk.split(':')[1])); F[q:q]=B
            s2=dict(st); n=dict(st[(V,M0)],F=canon.canonF(b,V,M0,F))
            if n['B'] and not n.get('exp'): n['B']=[(t,0) for t in n['F']]
            s2[(V,M0)]=n; v,dd,TT=sc(s2)
            if v>best[0]: best=(v,s2); print(v,'before chart',k,sk,B,flush=True)
pickle.dump({k:x for k,x in (best[1] or st).items() if x is not b.state[k]},open(out,'wb'))
print('END',best[0])
