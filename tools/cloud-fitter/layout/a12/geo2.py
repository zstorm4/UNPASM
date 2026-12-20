import sys
from h import *
st=base_state(); st.update(pickle.load(open('runs/comb1.pkl','rb'))); T=b.build(st)
v=int(sys.argv[1]); mat=sys.argv[2]; ts=[int(x) for x in sys.argv[3].split(',')]
def key(p): return tuple(round(x,2) for x in p)
G={ (t['vol'],t['mat'])+tuple(t['id']):i for i,t in enumerate(T)}
for tt in ts:
    i=G[(v,mat,tt,False)]; t=T[i]; V=[key(t['P'][3*c:3*c+3]) for c in range(3)]; out=[]
    for g in sorted(nb.cand.get((v,mat,tt,False),()),key=lambda g:G[g]):
        u=T[G[g]]; W=[key(u['P'][3*c:3*c+3]) for c in range(3)]
        sh=''.join(str(c) for c in range(3) if V[c] in W); d=sum(a*b for a,b in zip(t['N'],u['N']))
        out.append('%d.%s:%d%s@%s%s[%d]'%((u['vol'],)+lab(u)+(sh,'' if d>0.9 else '~',G[g])))
    print('%s:%d%s'%lab(t),i,[round(x,2) for x in t['N']],' '.join(out))
