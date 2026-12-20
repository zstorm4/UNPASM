import sys,random,copy,time,math,pickle,os; sys.path.insert(0,'tools')
from fsim2 import *; from init2 import retail_state
from estsim import Est
import warnings; warnings.filterwarnings('ignore')
OV=(2,3,4)
mats=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]; budget=float(sys.argv[2]); seed=int(sys.argv[3]); out=sys.argv[4]
init=sys.argv[5] if len(sys.argv)>5 else 'retail'
random.seed(seed)
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); es=Est(b)
import fastnb; fastnb.install(b)
st=dict(b.state)
if init=='retail':
    for vm in mats:
        r=retail_state(b,vm[0],vm[1]);
        if r: st[vm]=r
elif init!='base':
    st.update(pickle.load(open(init,'rb')))
def score(st):
    fl={}; T=b.build(st); r,d=evaluate(b,T,OV,fl)
    if any(r[v]<0 for v in OV): return (-1e9,0),r
    tot=sum(r[v] for v in OV); return (tot,-es.score(fl)),r
cur,cr=score(st); best=cur; bst=st; print('start',cur,cr,flush=True)
t0=time.time(); it=0
while time.time()-t0<budget:
    it+=1
    vm=random.choice(mats); s=copy.deepcopy(st[vm]); F=s['F']; B=s['B']; s.setdefault('form',{})
    k=random.random()
    if k<0.3:
        i=random.randrange(len(F)); j=max(0,min(len(F)-1,i+random.randint(-6,6))) if random.random()<0.8 else random.randrange(len(F))
        F.insert(j,F.pop(i))
    elif k<0.45:
        t=random.choice(F); c=s['form'].get(t,0); s['form'][t]=random.choice([x for x in range(5) if x!=c])
        if s['form'][t]==0: del s['form'][t]
    elif k<0.7:
        i=random.randrange(len(B)); j=max(0,min(len(B)-1,i+random.randint(-6,6))) if random.random()<0.8 else random.randrange(len(B))
        B.insert(j,B.pop(i))
    elif k<0.88:
        i=random.randrange(len(B)); B[i]=(B[i][0],random.choice([r for r in (0,1,2) if r!=B[i][1]]))
    else:
        i=random.randrange(len(B)); n=random.randint(2,4); blk=B[i:i+n]; rest=B[:i]+B[i+n:]; j=random.randrange(len(rest)+1); s['B']=rest[:j]+blk+rest[j:]
    st2=dict(st); st2[vm]=s
    v,r=score(st2)
    T=max(0.05,1.5*(1-(time.time()-t0)/budget))
    d=(v[0]-cur[0])+30*(v[1]-cur[1])
    if d>=0 or random.random()<math.exp(d/T):
        st=st2; cur=v
        if v>best:
            best=v; bst=st; print('best',best,r,'it',it,round(time.time()-t0),flush=True)
            pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
print('FINAL',best,'its',it,flush=True)
pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
