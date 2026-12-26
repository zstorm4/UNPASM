# tsearch.py vol mat secs out.pkl [seed]: two-sided material: fronts (with turns = form 1), front order, back order and
# back rotations searched so that the material's chart sequence equals retail's (rchart_v<vol>.pkl). Local evaluator.
import sys,os,pickle,random,time,copy; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
from local import Local
V=int(sys.argv[1]); M=sys.argv[2]; secs=float(sys.argv[3]); out=sys.argv[4]; random.seed(int(sys.argv[5]) if len(sys.argv)>5 else 1)
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); nb=fastnb.install(b)
loc=Local(b,nb,[(V,M)]); R=loc.R[V]
print('retail charts',len(R),[sorted('%d%s'%(t,s[0] if s=='b' else '') for (m,t,s) in c) for c in R])
s0=b.state[(V,M)]
# turns: prefix of charts holding a front (k minimal), the rest backs only
pos={}
for n,c in enumerate(R):
    for (m,t,sd) in c: pos[(t,sd)]=n
pairs=sorted(set(t for (t,sd) in pos))
def faces(t): return pos[(t,'f')],pos[(t,'b')]
k=max(min(faces(t)) for t in pairs)+1
front={}
for t in pairs:
    a,c=faces(t)
    if max(a,c)>=k: front[t]='f' if a<c else 'b'
for n in range(k):
    if any(front.get(t)==sd for (m,t,sd) in R[n]): continue
    for (m,t,sd) in sorted(R[n],key=lambda x:x[1]):
        if t not in front: front[t]=sd; break
for t in pairs:
    if t not in front: front[t]='f'
turn={t for t in pairs if front[t]=='b'}
print('k',k,'turn',sorted(turn))
F=[];Bl=[];Bab=[]
for n,c in enumerate(R):
    mem=sorted(c,key=lambda x:x[1])
    fr=[t for (m,t,sd) in mem if front[t]==sd]; bk=[t for (m,t,sd) in mem if front[t]!=sd]
    F+=fr; (Bl if n>=k else Bab).extend(bk)
B=Bl+Bab
st=dict(F=F,B=[(t,0) for t in B],exp=True,form={t:1 for t in turn})
def lcs(a,b_):
    m=[[0]*(len(b_)+1) for _ in range(len(a)+1)]
    for i in range(len(a)):
        for j in range(len(b_)): m[i+1][j+1]=m[i][j]+1 if a[i]==b_[j] else max(m[i][j+1],m[i+1][j])
    return m[-1][-1]
def score(s):
    S=dict(b.state); S[(V,M)]=s; ch=loc.charts(S)[V]
    k=0
    while k<len(ch) and k<len(R) and ch[k]==R[k]: k+=1
    if k==len(R) and len(ch)==len(R): return (99,k,0)
    return (lcs(ch,R),k,sum(1 for c in ch if c in loc.RS[V]))
if len(sys.argv)>6: st=pickle.load(open(sys.argv[6],'rb'))[(V,M)]
cur=st; best=score(cur); print('init',best,'turn',sorted(turn),flush=True)
t0=time.time(); n=len(F)
while time.time()-t0<secs and best[0]<99:
    s=copy.deepcopy(cur); k=random.random()
    if k<0.3:
        i=random.randrange(n); j=random.randrange(n); x=s['F'].pop(i); s['F'].insert(j,x)
    elif k<0.6:
        i=random.randrange(n); j=random.randrange(n); x=s['B'].pop(i)
        if random.random()<0.5: x=(x[0],random.randrange(3))
        s['B'].insert(j,x)
        if random.random()<0.3:
            q=random.randrange(n); t,r=s['B'][q]; s['B'][q]=(t,random.randrange(3))
    elif k<0.7:
        i=random.randrange(n); t,r=s['B'][i]; s['B'][i]=(t,(r+random.choice((1,2)))%3)
    elif k<0.8:
        t=random.randrange(n); fm=s['form']; tr=fm.get(t,0) in (1,2)
        f=random.choice((1,2) if tr else (0,3,4))
        if f: fm[t]=f
        else: fm.pop(t,None)
    elif k<0.95:
        i=random.randrange(n-1); s['F'][i],s['F'][i+1]=s['F'][i+1],s['F'][i]
    else:
        L_=s['B']; i=random.randrange(n); j=random.randrange(i,min(n,i+5))+1; blk=L_[i:j]; del L_[i:j]; p=random.randrange(len(L_)+1); L_[p:p]=blk
    sc=score(s)
    if sc>=best:
        if sc>best: print(round(time.time()-t0,1),sc,flush=True)
        cur=s; best=sc
print('END',best,'of',len(R),'turns',sorted(cur['form']),'F',cur['F'],'B',cur['B'])
pickle.dump({(V,M):cur},open(out,'wb'))
