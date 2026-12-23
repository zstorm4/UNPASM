# lsa.py group init.pkl|- seconds out seed [forms] : simulated annealing on the local group objective
import sys,copy,time,pickle,random,math; sys.path.insert(0,'tools')
from local import *; import warnings; warnings.filterwarnings('ignore')
grp=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); nb=fastnb.install(b); Lc=Local(b,nb,grp)
st=dict(b.state)
if sys.argv[2]!='-': st.update({k:v for k,v in pickle.load(open(sys.argv[2],'rb')).items() if k in grp})
budget=float(sys.argv[3]); out=sys.argv[4]; random.seed(int(sys.argv[5])); FORMS=[int(x) for x in (sys.argv[6] if len(sys.argv)>6 else '0,1').split(',')]
def sc(st):
    (t,p),d=Lc.score(st); return 100*t+p,d
def rmove(st):
    vm=random.choice(grp); s=copy.deepcopy(st[vm]); F=s['F']; B=s['B']; r=random.random()
    if r<0.3 or not B:
        t=random.choice(F); i=F.index(t); F.remove(t); j=max(0,min(len(F),i+random.randint(-8,8))) if random.random()<0.7 else random.randrange(len(F)+1); F.insert(j,t)
    elif r<0.6:
        i=random.randrange(len(B)); x=B.pop(i); j=max(0,min(len(B),i+random.randint(-8,8))) if random.random()<0.7 else random.randrange(len(B)+1); B.insert(j,x)
    elif r<0.8:
        i=random.randrange(len(B)); B[i]=(B[i][0],random.choice([q for q in range(3) if q!=B[i][1]]))
    else:
        if len(FORMS)<2: return rmove(st)
        t=random.choice(F); c=random.choice([q for q in FORMS if q!=s.setdefault('form',{}).get(t,0)])
        if c: s['form'][t]=c
        else: s['form'].pop(t,None)
    st2=dict(st); st2[vm]=s; return st2
cur,d=sc(st); best=cur; bst=st; t0=time.time(); it=0; T0=float(__import__("os").environ.get("T0","60"))
print('start',cur,d,flush=True)
while time.time()-t0<budget:
    it+=1; temp=T0*(1-(time.time()-t0)/budget)+1
    st2=rmove(st)
    if random.random()<0.3: st2=rmove(st2)
    s2,d2=sc(st2)
    if s2>=cur or random.random()<math.exp((s2-cur)/temp):
        st=st2; cur=s2
        if s2>best:
            best=s2; bst=st; print('best',best,d2,'it',it,round(time.time()-t0),flush=True)
            pickle.dump({k:bst[k] for k in grp},open(out+'.pkl','wb'))
print('FINAL',best,'its',it,flush=True)
pickle.dump({k:bst[k] for k in grp},open(out+'.pkl','wb'))
