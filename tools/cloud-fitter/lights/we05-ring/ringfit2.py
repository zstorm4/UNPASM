import sys; sys.path.insert(0,'/home/user/work/we05m/agentD'); from ring import *; from lt import cnt
src,out=sys.argv[1],sys.argv[2]; L=load(src); A=angles(L); l0=[l for l in L if l['name']=='lmfit011'][0]
p=dict(cx=-61.585,cz=-126.53125,y=-133.516,R=178.2625,th0=0.0,P=l0['r']*l0['i'],g=l0['col'][1],b=l0['col'][2])
p.update(eval(sys.argv[3])); st=eval(sys.argv[5]) if len(sys.argv)>5 else dict(cx=.1,cz=.1,y=.03,R=.1,th0=.05,P=.5,g=.002,b=.002)
def mk(q): q=dict(q); P=q.pop('P'); g=q.pop('g'); b=q.pop('b'); return make(L,A,P=P,col=[1,g,b],**q)
def ev(ps):
    fs=[]
    for k,q in enumerate(ps): f='/home/user/work/we05m/agentD/L/rf2_%d.lights'%k; save(f,mk(q)); fs.append(f)
    r=cnt(fs); return [r[f][1] for f in fs]
best=ev([p])[0]; print('start',best,p,flush=True)
for rnd in range(int(sys.argv[4])):
    ps=[]
    for k in st:
        for s in (-1,1): q=dict(p); q[k]+=s*st[k]; ps.append(q)
    r=ev(ps); i=min(range(len(r)),key=lambda j:r[j])
    if r[i]<best:
        best=r[i]; k=list(st)[i//2]; s=(-1,1)[i%2]
        # try going further along the same line
        while True:
            q=dict(ps[i]); q[k]+=s*st[k]; v=ev([q])[0]
            if v<best: best=v; ps[i]=q
            else: break
        p=ps[i]; print(rnd,best,{k:round(v,5) for k,v in p.items()},flush=True)
    else:
        for k in st: st[k]/=2
        print(rnd,'halve',best,flush=True)
save(out,mk(p)); print('final',best,p)
