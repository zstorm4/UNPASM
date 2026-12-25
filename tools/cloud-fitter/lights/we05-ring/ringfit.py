import sys; sys.path.insert(0,'/home/user/work/we05m/agentD'); from ring import *; from lt import cnt
src,out=sys.argv[1],sys.argv[2]; L=load(src); A=angles(L)
p=dict(cx=-61.71,cz=-126.5,y=-133.466,R=178.2,th0=0.0)
if len(sys.argv)>3: p.update(eval(sys.argv[3]))
st=eval(sys.argv[5]) if len(sys.argv)>5 else dict(cx=.5,cz=.5,y=.1,R=.5,th0=.2)
def ev(ps):
    fs=[]
    for k,q in enumerate(ps): f='/home/user/work/we05m/agentD/L/rf_%d.lights'%k; save(f,make(L,A,**q)); fs.append(f)
    r=cnt(fs); return [r[f][1] for f in fs]
best=ev([p])[0]; print('start',best,p,flush=True)
for rnd in range(int(sys.argv[4]) if len(sys.argv)>4 else 6):
    ps=[]
    for k in st:
        for s in (-1,1): q=dict(p); q[k]+=s*st[k]; ps.append(q)
    r=ev(ps); i=min(range(len(r)),key=lambda j:r[j])
    if r[i]<best: best=r[i]; p=ps[i]; print(rnd,best,p,flush=True)
    else:
        for k in st: st[k]/=2
        print(rnd,'halve',best,flush=True)
save(out,make(L,A,**p)); print('final',best,p)
