# anneal.py mats init.pkl seconds out seed : SA on prefix objective (both vols), restricted forms
import sys,copy,time,pickle,random,math; sys.path.insert(0,'tools')
from fsim2 import *; import rep,fastnb,warnings; warnings.filterwarnings('ignore')
mats=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[2],'rb'))); budget=float(sys.argv[3]); out=sys.argv[4]; random.seed(int(sys.argv[5]))
RET={v:[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%v,'rb'))] for v in (2,3)}
RSET={v:set(RET[v]) for v in RET}
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
def score(st):
    T=b.build(st); E=rep.neighbours(T); s=0; ks={}
    for v in (2,3):
        ch=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,v)]
        k=0
        while k<len(ch) and k<len(RET[v]) and ch[k]==RET[v][k]: k+=1
        m=sum(1 for c in ch if c in RSET[v]); s+=10*k+m; ks[v]=k
    return s,ks
def rmove(st):
    vm=random.choice(mats); s=copy.deepcopy(st[vm]); F=s['F']; B=s['B']
    r=random.random()
    if r<0.35 or not B:
        t=random.choice(F); F.remove(t); F.insert(random.randrange(len(F)+1),t)
    elif r<0.7:
        i=random.randrange(len(B)); x=B.pop(i); B.insert(random.randrange(len(B)+1),x)
    elif r<0.85:
        i=random.randrange(len(B)); B[i]=(B[i][0],random.choice([q for q in range(3) if q!=B[i][1]]))
    else:
        t=random.choice(F); c=random.choice([q for q in range(3) if q!=s.setdefault('form',{}).get(t,0)])
        if c: s['form'][t]=c
        else: s['form'].pop(t,None)
    st2=dict(st); st2[vm]=s; return st2
cur,ks=score(st); best=cur; bst=st; t0=time.time(); it=0; T0=6.0
print('start',cur,ks,flush=True)
while time.time()-t0<budget:
    it+=1; temp=T0*(1-(time.time()-t0)/budget)+0.3
    st2=rmove(st)
    if random.random()<0.3: st2=rmove(st2)
    sc,k2=score(st2)
    if sc>=cur or random.random()<math.exp((sc-cur)/temp):
        st=st2; cur=sc
        if sc>best:
            best=sc; bst=st; print('best',best,k2,'it',it,round(time.time()-t0),flush=True)
            pickle.dump({k:x for k,x in bst.items() if x is not b.state[k]},open(out+'.pkl','wb'))
print('FINAL',best,'its',it,flush=True)
