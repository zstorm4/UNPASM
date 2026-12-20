import sys,random,copy,time,math,pickle,json; sys.path.insert(0,'tools')
from fsim import *; from writer import write
from estsim import Est
import warnings; warnings.filterwarnings('ignore')
OV=(2,3,4); mats=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[2].split(',')]; budget=float(sys.argv[3]); seed=int(sys.argv[4]); bdir=sys.argv[5]; out=sys.argv[6]
init=sys.argv[7] if len(sys.argv)>7 else None
random.seed(seed)
b=Base(bdir+'/pkx.csv',bdir+'/store/we06multi06.txt')
st=dict(b.state)
if init:
    for p in init.split(','): st.update(pickle.load(open(p,'rb')))
es=Est(b)
import os
PEN=os.environ.get('PEN3')
b3={k:v for k,v in {}.items()}
def score(st):
    fl={}; T=b.build(st); r,d=evaluate(b,T,OV,fl); sc=es.score(fl)
    if PEN:
        lost=sum(1 for k,a in fl.items() if k[0]==3 and not a and es.map.get(k) is not None and not es.off[es.map[k]])
        sc+=0.01*lost
    return -sc,tuple(r[v] for v in OV)
cur=score(st); best=cur; bst=st; print('start',cur,flush=True)
t0=time.time(); it=0
def dflt(s): return s['B']==[(t,0) for t in s['F']]
while time.time()-t0<budget:
    it+=1
    vm=random.choice(mats); s=copy.deepcopy(st[vm]); F=s['F']; B=s['B']
    k=random.random() if B else 0.0
    if k<0.35:
        follow=dflt(s) and random.random()<0.6
        i=random.randrange(len(F)); j=max(0,min(len(F)-1,i+random.randint(-10,10))) if random.random()<0.8 else random.randrange(len(F))
        F.insert(j,F.pop(i))
        if follow: s['B']=[(t,0) for t in F]
    elif k<0.7:
        i=random.randrange(len(B)); j=max(0,min(len(B)-1,i+random.randint(-10,10))) if random.random()<0.8 else random.randrange(len(B))
        B.insert(j,B.pop(i))
    elif k<0.85:
        i=random.randrange(len(B)); B[i]=(B[i][0],random.choice([r for r in (0,1,2) if r!=B[i][1]]))
    else:
        # move a block of backs
        i=random.randrange(len(B)); n=random.randint(2,4); blk=B[i:i+n]; rest=B[:i]+B[i+n:]; j=random.randrange(len(rest)+1); s['B']=rest[:j]+blk+rest[j:]
    st2=dict(st); st2[vm]=s
    v=score(st2)
    T=max(0.0002,0.002*(1-(time.time()-t0)/budget))
    d=(v[0]-cur[0])
    if d>=0 or random.random()<math.exp(d/T):
        st=st2; cur=v
        if v>best:
            best=v; bst=st; print('best',best,'it',it,round(time.time()-t0),flush=True)
            pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
print('FINAL',best,'its',it,flush=True)
pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
write(b,bst,out+'/store/we06multi06.txt')
