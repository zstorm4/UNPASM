# pairs.py group init.pkl vm tris win out : all single and pair moves (F/B moves within +-win, back rotations, front forms 3/4) of tris
import sys,copy,time,pickle,itertools; sys.path.insert(0,'tools')
from local import *; import warnings; warnings.filterwarnings('ignore')
grp=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); nb=fastnb.install(b); Lc=Local(b,nb,grp)
st=dict(b.state)
if sys.argv[2]!='-': st.update({k:v for k,v in pickle.load(open(sys.argv[2],'rb')).items() if k in grp})
vm=(int(sys.argv[3].split(':')[0]),sys.argv[3].split(':')[1]); R=[int(x) for x in sys.argv[4].split(',')]; W=int(sys.argv[5]); out=sys.argv[6]
FORMS=[int(x) for x in (sys.argv[7] if len(sys.argv)>7 else '3,4').split(',')]
def moves(s0):
    for t in R:
        i=s0['F'].index(t)
        for j in range(max(0,i-W),min(len(s0['F']),i+W+1)):
            if j!=i: yield ('F',t,j)
        bi=[x[0] for x in s0['B']].index(t)
        for j in range(max(0,bi-W),min(len(s0['B']),bi+W+1)):
            if j!=bi: yield ('B',t,j)
        for r in range(3):
            if s0['B'][bi][1]!=r: yield ('r',t,r)
        for c in [0]+FORMS:
            if s0.get('form',{}).get(t,0)!=c: yield ('f',t,c)
def apply(s0,m):
    s=copy.deepcopy(s0); k,t,a=m
    if k=='F': s['F'].remove(t); s['F'].insert(a,t)
    elif k=='B':
        bi=[x[0] for x in s['B']].index(t); x=s['B'].pop(bi); s['B'].insert(a,x)
    elif k=='r':
        bi=[x[0] for x in s['B']].index(t); s['B'][bi]=(t,a)
    else:
        s.setdefault('form',{})
        if a: s['form'][t]=a
        else: s['form'].pop(t,None)
    return s
def score(s):
    st2=dict(st); st2[vm]=s; return Lc.score(st2)
def dump(bs):
    d={k:st[k] for k in grp}; d[vm]=bs; pickle.dump(d,open(out+'.pkl','wb'))
best,d=score(st[vm]); print('start',best,d,flush=True); bs=None; T=time.time()
M1=list(moves(st[vm])); print('singles',len(M1),flush=True)
for m1 in M1:
    s1=apply(st[vm],m1); sc,d=score(s1)
    if sc>best: best=sc; bs=s1; print('best1',sc,d,m1,flush=True); dump(bs)
    for m2 in moves(s1):
        if m2[1]==m1[1] and m2[0]==m1[0]: continue
        s2=apply(s1,m2); sc,d=score(s2)
        if sc>best: best=sc; bs=s2; print('best2',sc,d,m1,m2,round(time.time()-T),flush=True); dump(bs)
print('END',best,round(time.time()-T))
if bs is None: dump(st[vm])
