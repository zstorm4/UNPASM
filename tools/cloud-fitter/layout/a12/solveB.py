import sys
from gen import *
from g44 import perms,FG,BG
vms=[(3,'44'),(2,'25')]; g=Gen(vms); st0=g.st0
G=set(int(x) for x in sys.argv[1].split(',')); H=[int(x) for x in sys.argv[2].split(',')]
Gl=sorted(G)
s25=st0[(2,'25')]; f25=s25.get('form',{})
def lab_ok(ch):
    m44=[c for c in ch[3] if any(l[0]=='44' and l[1] in G for l in c)]
    R=[c for c in RET[3] if any(l[0]=='44' and l[1] in G for l in c)]
    oth3=[c for c in ch[3] if not any(l[0]=='44' for l in c)]
    oth3b=[c for c in g.base[3] if not any(l[0]=='44' for l in c)]
    return m44,R,(ch[2]==g.base[2] and oth3==oth3b)
best={}; n=0; sols=[]
for fg in perms(FG,G):
  for bg in perms(BG,G):
    for frs in itertools.product((0,3,4),repeat=len(Gl)):
      for brs in itertools.product(range(3),repeat=len(Gl)):
        s44=copy.deepcopy(st0[(3,'44')]); s44['F']=fg[0]; br=dict(zip(Gl,brs)); s44['B']=[(x,br.get(x,0)) for x in bg[0]]; s44['form']={t:c for t,c in zip(Gl,frs) if c}
        for hf in itertools.product(*[((0,3,4) if not REVF[f25.get(h,0)] else (1,2,5)) for h in H]):
          for hb in itertools.product(range(3),repeat=len(H)):
            s=copy.deepcopy(s25); fm=dict(f25); 
            for h,c in zip(H,hf):
                fm[h]=c
                if c==0: del fm[h]
            s['form']=fm; hbd=dict(zip(H,hb)); s['B']=[(x,hbd.get(x,r)) for x,r in s25['B']]
            st=dict(st0); st[(3,'44')]=s44; st[(2,'25')]=s
            m,R,ok=lab_ok(g.charts(st)); n+=1
            key=(tuple(fmt(c) for c in m),ok)
            if key not in best: best[key]=(fg[0],bg[0],frs,brs,hf,hb)
            if ok and m==R: sols.append((fg[0],bg[0],frs,brs,hf,hb))
print('evals',n,'sols',len(sols)); print('target',[fmt(c) for c in R])
for k,v in sorted(best.items(),key=lambda kv:-sum(a==fmt(c) for a,c in zip(kv[0][0],R)))[:12]: print(k,v[2:])
pickle.dump(sols,open('runs/solveB_%s.pkl'%sys.argv[1].replace(',','_'),'wb'))
