# why.py vol state : first off-place chart, its retail charts, missing earlier retail charts, links
import sys,pickle; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from probe import *
v=int(sys.argv[1]); st=pickle.load(open(sys.argv[2],'rb')); pos,rot=posrot(st); E=F.all_E(pos,rot)
S,R=w.seq(st); El=w.neighbours(S,R); ok,first,ch,B,pl,pg,rows=w.score(S,R,El,v,True)
t2r={}
for i,c in enumerate(RET[v]):
    for r in c[0]: t2r[r]=(i,c)
fs=frozenset(S[x] for x in ch[first][1]); print('ok',ok,'first',first,'sim chart',sorted(fs)[:12],len(fs),'at',pl[first])
for i,c in sorted(set((t2r[r][0],t2r[r][1][1:3]) for r in fs)): print(' ret chart',i,c,sorted(RET[v][i][0])[:12],len(RET[v][i][0]))
placed=set(frozenset(S[x] for x in ch[q][1]) for q in range(first))
ri=min(t2r[r][0] for r in fs)
miss=[(i,c[1:3],min(pos[r] for r in c[0]),sorted(c[0])[:6]) for i,c in enumerate(RET[v][:ri+1]) if c[0] not in placed]
print(' retail charts up to',ri,'not placed:',miss[:8])
if len(sys.argv)>3:
    for r in sorted(fs|RET[v][ri][0]): print(r,'m',w.mat[r],'p',pos[r],'rot',rot[r],'ax',w.nrm(r,rot[r])[1],'E',E[r],'part',[(j,pos[j],w.part[r][j]) for j in sorted(w.part[r],key=lambda j:pos[j])])
