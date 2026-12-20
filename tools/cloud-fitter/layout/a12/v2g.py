import sys,itertools,random
from gen import *
vm=(int(sys.argv[1]),sys.argv[2]); G=[int(x) for x in sys.argv[3].split(',')]
st0=base_state(); st0.update(pickle.load(open('runs/comb1.pkl','rb')))
g=Gen([vm]); g.st0=st0; g.base=g.charts(st0)
v=vm[0]; mat=vm[1]
Rv=[c for c in RET[v] if any(l[0]==mat and l[1] in G for l in c)]
def cid(x):
    for k,c in enumerate(Rv):
        if (mat,x,'f') in c: return k
F0=st0[vm]['F']; slots=sorted(F0.index(x) for x in G)
others=lambda ch:[c for c in ch[v] if not any(l[0]==mat and l[1] in G for l in c)]
oth0=others(g.base)
def ev(F,fm):
    s=copy.deepcopy(st0[vm]); s['F']=F; s['form']={**{k:c for k,c in s.get('form',{}).items() if k not in G},**{k:c for k,c in fm.items() if c}}
    st=dict(st0); st[vm]=s; ch=g.charts(st)
    mine=[c for c in ch[v] if any(l[0]==mat and l[1] in G for l in c)]
    return mine,others(ch)==oth0,s
good=[]; n=0; seen={}
mode=sys.argv[4] if len(sys.argv)>4 else 'perm'
forms=(0,3,4)
def perms():
    for p in itertools.permutations(G):
        s=[]
        for x in p:
            c=cid(x)
            if c not in s: s.append(c)
        if s==sorted(s): yield p
for p in perms():
    F=list(F0)
    for i,x in zip(slots,p): F[i]=x
    fl=[ {} ] if mode=='perm' else [dict(zip(G,f)) for f in itertools.product(forms,repeat=len(G))]
    for fm in fl:
        m,ok,s=ev(F,fm); n+=1; k=tuple(fmt(c) for c in m); seen[k]=seen.get(k,0)+1
        if ok and m==Rv: good.append((p,fm,s))
print('evals',n,'good',len(good)); print('target',[fmt(c) for c in Rv])
for k,c in sorted(seen.items(),key=lambda kv:-sum(a==fmt(b) for a,b in zip(kv[0],Rv)))[:6]: print(c,k)
for x in good[:5]: print(x[0],x[1])
pickle.dump(good,open('runs/v2g_%s_%s.pkl'%(sys.argv[2],mode),'wb'))
