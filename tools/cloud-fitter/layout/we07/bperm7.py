# exhaustive permutation of a set of rows inside one block (keeping their slots), best chart prefix for volume v
# usage: bperm7.py vol state|base rows(comma) [out.pkl]
import sys,itertools,pickle; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from probe import *
v=int(sys.argv[1]); st=base_state(w) if sys.argv[2]=='base' else pickle.load(open(sys.argv[2],'rb'))
rows=[int(x) for x in sys.argv[3].split(',')]
RT=[c[0] for c in RET[v]]
VR=[int(r) for r in np.nonzero(w.vol==v)[0]]
bi=[i for i,(k,ts) in enumerate(st) if rows[0] in [e[0] for e in ts]][0]
ts=st[bi][1]; idx=sorted(q for q,e in enumerate(ts) if e[0] in rows); ents=[ts[q] for q in idx]
pos0,rot0=posrot(st); E0=F.all_E(pos0,rot0); comps=set(F.comp[r] for r in rows)
res=[]
for perm in itertools.permutations(range(len(ents))):
    for q,p in zip(idx,perm): ts[q]=ents[p]
    pos,rot=posrot(st); E=dict(E0)
    for c in comps: E.update(F.comp_E(c,pos,rot))
    k,fs,_=F.charts(sorted(VR,key=lambda r:pos[r]),rot,E,v,RT)
    res.append(((k,-len(fs^(RT[k] if k<len(RT) else frozenset()))),[e[0] for e in (ents[p] for p in perm)]))
res.sort(reverse=True)
for r in res[:5]: print(r)
for q,p in zip(idx,range(len(ents))): ts[q]=ents[p]
if len(sys.argv)>4:
    perm=res[0][1]; 
    for q,row in zip(idx,perm): ts[q]=[e for e in ents if e[0]==row][0]
    pickle.dump(st,open(sys.argv[4],'wb'))
