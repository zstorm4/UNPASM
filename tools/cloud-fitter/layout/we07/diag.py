import sys,pickle; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
w=pickle.load(open('w_base.pkl','rb')); RET=pickle.load(open('ret2.pkl','rb'))
st=pickle.load(open(sys.argv[1],'rb')) if sys.argv[1]!='base' else base_state(w)
vols=[int(x) for x in sys.argv[2].split(',')]
S,R=w.seq(st); E=w.neighbours(S,R)
pos={r:k for k,r in enumerate(S)}
def desc(row): return '%d(m%d t%d r%d p%d)'%(row,w.mat[row],w.tri[row],R[pos[row]],pos[row])
for v in vols:
    ch=w.charts(S,R,E,v); RT=RET[v]
    k=0
    while k<min(len(ch),len(RT)) and frozenset(S[x] for x in ch[k][1])==RT[k][0]: k+=1
    print('vol',v,'sim charts',len(ch),'retail',len(RT),'first diff',k)
    for q in range(k,min(k+2,len(ch))):
        sc=frozenset(S[x] for x in ch[q][1])
        print(' sim',q,sorted(desc(r) for r in sc))
        print(' ret',q,sorted(desc(r) for r in RT[q][0]))
        # neighbours of retail chart members in E
        for r in sorted(RT[q][0]|sc):
            i=pos[r]; print('   ',desc(r),'E',[desc(S[j]) if j>=0 else '-' for j in E[i]],'partners',[desc(j) for j in sorted(w.part[r],key=lambda j:pos[j])])
