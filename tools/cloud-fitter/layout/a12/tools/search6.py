# SA on chart-sequence agreement with retail (prefix + matched charts), vols 2 and 3
import sys,random,copy,time,math,pickle,os; sys.path.insert(0,'tools')
from fsim2 import *; from init2 import retail_state
import rep, fastnb
import warnings; warnings.filterwarnings('ignore')
mats=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]; budget=float(sys.argv[2]); seed=int(sys.argv[3]); out=sys.argv[4]
init=sys.argv[5] if len(sys.argv)>5 else 'retail'
random.seed(seed)
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b)
RET={v:[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%v,'rb'))] for v in (2,3)}
RSET={v:set(RET[v]) for v in RET}
VOLS=sorted(set(v for v,_ in mats))
st=dict(b.state)
if init=='retail':
    for vm in mats:
        r=retail_state(b,vm[0],vm[1])
        if r: st[vm]=r
elif init!='base': st.update(pickle.load(open(init,'rb')))
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
def score(st):
    T=b.build(st); E=rep.neighbours(T); sc=0; det={}
    for v in VOLS:
        ch=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,v)]
        k=0
        while k<len(ch) and k<len(RET[v]) and ch[k]==RET[v][k]: k+=1
        m=sum(1 for c in ch if c in RSET[v]); sc+=k+0.2*m; det[v]=(k,m)
    return sc,det
cur,cd=score(st); best=cur; bst=st; print('start',cur,cd,flush=True)
t0=time.time(); it=0
while time.time()-t0<budget:
    it+=1
    vm=random.choice(mats); s=copy.deepcopy(st[vm]); F=s['F']; B=s['B']; s.setdefault('form',{})
    k=random.random() if B else random.random()*0.3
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
    v,dd=score(st2)
    T=max(0.05,1.0*(1-(time.time()-t0)/budget))
    d=v-cur
    if d>=0 or random.random()<math.exp(d/T):
        st=st2; cur=v
        if v>best:
            best=v; bst=st; print('best',round(best,1),dd,'it',it,round(time.time()-t0),flush=True)
            pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
print('FINAL',best,'its',it,flush=True)
pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
