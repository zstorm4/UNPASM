from h import *
st=base_state(); T=b.build(st)
def key(p): return tuple(round(x,2) for x in p)
idx=[i for i,t in enumerate(T) if t['vol']==3 and t['mat']=='44' and not t['back']]
for i in idx:
    t=T[i]; V=[key(t['P'][3*c:3*c+3]) for c in range(3)]
    out=[]
    for j in b.__dict__.get('x',[]) or nb.cand.get(gid:=((t['vol'],t['mat'])+tuple(t['id'])),()):
        pass
    for g in sorted(nb.cand.get((t['vol'],t['mat'])+tuple(t['id']),())):
        jj=[k for k,u in enumerate(T) if (u['vol'],u['mat'])+tuple(u['id'])==g][0]; u=T[jj]
        W=[key(u['P'][3*c:3*c+3]) for c in range(3)]
        sh=tuple(sorted(c for c in range(3) if V[c] in W))
        d=sum(a*b for a,b in zip(t['N'],u['N']))
        out.append('%s:%d%s@%s%s'%(lab(u)+(''.join(map(str,sh)),'' if d>0.9 else '~')))
    print('%s:%d%s'%lab(t),V,' '.join(out))
