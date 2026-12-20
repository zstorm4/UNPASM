import sys,random,math
from loc import *
vm=(3,'44'); L=Loc(vm)
FG=[[0],[1,2],[11],[3],[8],[6,9],[7],[12],[13],[5,10,15,16,17,18],[4,14]]
BG=[[2],[0],[1],[3,8],[11],[6],[7],[9],[12,13],[5,15,17,18],[10,16],[14],[4]]
st0=base_state(); base_ch=L.charts(st0)
base_other=[c for c in base_ch if not any(l[0]=='44' for l in c)]
def mk(fg,bg,fr,br):
    s=copy.deepcopy(st0[vm]); s['F']=[x for g in fg for x in g]; s['B']=[(x,br[x]) for g in bg for x in g]
    s['form']={t:c for t,c in fr.items() if c}; return s
def sc(s):
    st=dict(st0); st[vm]=s; k,m,mine,ch=L.score(st)
    oth=[c for c in ch if not any(l[0]=='44' for l in c)]
    pen=0 if oth==base_other else 50
    return m+0.01*k-pen,(k,m)
seed=int(sys.argv[1]); iters=int(sys.argv[2]); random.seed(seed)
fg=[list(g) for g in FG]; bg=[list(g) for g in BG]
fr={t:0 for t in range(19)}; br={t:0 for t in range(19)}
if seed%2:
    for t in range(19): fr[t]=random.choice((0,3,4)); br[t]=random.randrange(3)
cur,ck=sc(mk(fg,bg,fr,br)); best=(cur,ck,copy.deepcopy((fg,bg,fr,br)))
Tm=1.0
for it in range(iters):
    T=max(0.05,Tm*(1-it/iters))
    fg2=[list(g) for g in fg]; bg2=[list(g) for g in bg]; fr2=dict(fr); br2=dict(br)
    r=random.random()
    if r<0.35: t=random.randrange(19); fr2[t]=random.choice([c for c in (0,3,4) if c!=fr[t]])
    elif r<0.7: t=random.randrange(19); br2[t]=random.choice([c for c in range(3) if c!=br[t]])
    elif r<0.85:
        g=random.choice([g for g in fg2 if len(g)>1]); i,j=random.sample(range(len(g)),2); g[i],g[j]=g[j],g[i]
    else:
        g=random.choice([g for g in bg2 if len(g)>1]); i,j=random.sample(range(len(g)),2); g[i],g[j]=g[j],g[i]
    v,k=sc(mk(fg2,bg2,fr2,br2))
    if v>=cur or random.random()<math.exp((v-cur)/T):
        fg,bg,fr,br,cur,ck=fg2,bg2,fr2,br2,v,k
        if v>best[0]: best=(v,k,copy.deepcopy((fg,bg,fr,br))); print(it,'best',v,k,flush=True)
            
print('END',best[0],best[1]); pickle.dump(best,open('runs/sa44_%d.pkl'%seed,'wb'))
