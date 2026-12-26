# autofix.py init.pkl vm vol out minutes: repeatedly move whole back-charts (blocks of backs) around the first off-place chart
import sys,copy,pickle,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[1],'rb')))
vm=(int(sys.argv[2].split(':')[0]),sys.argv[2].split(':')[1]); V=int(sys.argv[3]); out=sys.argv[4]; budget=float(sys.argv[5])*60
OTH=[v for v in (3,4) if v!=V]; T0=time.time()
def ev(s):
    st2=dict(st); st2[vm]=s; T=b.build(st2); r,d=evaluate(b,T,(3,4))
    return (all(r[v]>=base_r[v] for v in OTH), d[V][0] if d[V][0] is not None else 99999, sum(r.values())),d,T
base_r={3:0,4:0}; _,d,T=ev(st[vm]); 
st2=dict(st); r0,_=evaluate(b,b.build(st2),(3,4)); base_r=dict(r0)
cur,d,T=ev(st[vm]); print('start',cur,flush=True)
while time.time()-T0<budget:
    first,ch,per=d[V]
    if first is None: break
    s0=st[vm]; improved=False
    RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
    cands=[set(t for m,t,sd in RC[first][1] if m==vm[1] and sd=='b')]+[set(T[i]['id'][0] for i in ch[n] if T[i]['mat']==vm[1] and T[i]['id'][1]) for n in range(first,min(first+4,len(ch)))]
    for R in cands:
        if not R: continue
        blk=[x for x in s0['B'] if x[0] in R]; rest=[x for x in s0['B'] if x[0] not in R]
        p0=[x[0] for x in rest].index(s0['B'][[x[0] for x in s0['B']].index(blk[0][0])-0][0]) if False else None
        best=cur; bs=None
        p0=[x[0] for x in s0['B']].index(blk[0][0])
        for p in range(max(0,p0-40),min(len(rest)+1,p0+41)):
            s=copy.copy(s0); s['B']=rest[:p]+blk+rest[p:]; v,_,_=ev(s)
            if v>best: best=v; bs=s
        if bs is not None:
            st[vm]=bs; cur,d,T=ev(bs); improved=True
            print('move chart',sorted(R),'->',cur,round(time.time()-T0),flush=True)
            dd={k:x for k,x in st.items() if x is not b.state[k]}; pickle.dump(dd,open(out+'.pkl','wb'))
            break
    if not improved: print('stuck at',cur,flush=True); break
print('END',cur)
