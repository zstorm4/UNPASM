# greedy.py <vol> <objective first|total> <steps> <outprefix> [init pkls]
import sys,copy,pickle,time; sys.path.insert(0,'tools')
from fsim import *; from writer import write
from multiprocessing import Pool
VOL=int(sys.argv[1]); OBJ=sys.argv[2]; STEPS=int(sys.argv[3]); OUT=sys.argv[4]
b=Base('base/pkx.csv','base/store/we06multi06.txt')
st=dict(b.state)
if len(sys.argv)>5:
    for p in sys.argv[5].split(','): st.update(pickle.load(open(p,'rb')))
def key(st):
    T=b.build(st); r,d=evaluate(b,T,(2,3,4)); tot=sum(r.values()); f=d[VOL][0]
    f=10**6 if f is None else f
    return ((f,tot) if OBJ=='first' else (tot,f)),r,d,T
def ev(args):
    vm,s=args; s2=dict(st); s2[vm]=s; k,r,_,_=key(s2); return k,r
def moves(st,d,T):
    first,ch,per=d[VOL]; out=[]
    bad=[n for n,p in enumerate(per) if not p][:3]
    tris=[i for n in bad for i in ch[n]]
    for i in tris:
        t=T[i]; vm=(t['vol'],t['mat']); s0=st[vm]
        if vm not in b.state or len(s0['F'])>70 and not t['id'][1]: 
            if len(s0['F'])>70:
                F=s0['F']; p=F.index(t['id'][0])
                for q in range(max(0,p-15),min(len(F),p+16)):
                    if q==p: continue
                    s=copy.deepcopy(s0); s['F'].insert(q,s['F'].pop(p)); out.append((vm,s))
            continue
        F=s0['F']; B=s0['B']; tid=t['id'][0]
        if not t['id'][1]:
            p=F.index(tid)
            for q in range(len(F)):
                if q==p: continue
                s=copy.deepcopy(s0); s['F'].insert(q,s['F'].pop(p)); out.append((vm,s))
                if B==[(x,0) for x in F]:
                    s=copy.deepcopy(s); s['B']=[(x,0) for x in s['F']]; out.append((vm,s))
        else:
            p=[k for k,(x,r) in enumerate(B) if x==tid][0]
            for q in range(len(B)):
                if q==p: continue
                s=copy.deepcopy(s0); s['B'].insert(q,s['B'].pop(p)); out.append((vm,s))
            for r in (0,1,2):
                if r!=B[p][1]: s=copy.deepcopy(s0); s['B'][p]=(tid,r); out.append((vm,s))
    return out
cur,r,d,T=key(st); print('start',cur,r,flush=True)
for step in range(STEPS):
    M=moves(st,d,T)
    if not M: break
    with Pool(4) as pool: res=pool.map(ev,M,chunksize=4)
    k=max(range(len(res)),key=lambda k:res[k][0])
    if res[k][0]<=cur: print('stuck',cur,len(M),flush=True); break
    vm,s=M[k]; st=dict(st); st[vm]=s; cur,r,d,T=key(st)
    print('step',step,cur,r,vm,len(M),flush=True)
    pickle.dump({kk:x for kk,x in st.items() if x is not b.state[kk]},open(OUT+'.pkl','wb'))
print('FINAL',cur,r)
