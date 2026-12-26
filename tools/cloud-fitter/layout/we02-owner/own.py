# own.py: direct light (no shadows) at pasm's texel centres of tris 1768/1769 for each owner hypothesis, vs the sim's ldump
import sys, math
LT=[l.split() for l in open('/home/user/work/we02/swarm/map1P/s/cur.lights') if not l.startswith('#')]
lights=[]
for t in LT:
    name,typ=t[0],int(t[1]); x,y,z,dx,dy,dz,rad,r,g,b,it=map(float,t[2:13])
    if typ!=1: continue
    lights.append((name,x,y,z,rad,r*it,g*it,b*it))
# corners: world, texel uv (ours, from score.py/lmv), vertex normals (compiled)
T={1769:([(33.46,18.873,-7.6517),(34.154,19.018,-7.3966),(13.97,19.072,-6.8527)],[(632.32,531.94),(633.19,532.25),(607.96,532.93)],
          [(-0.0105,0.8794,-0.4760),(0.0267,0.2634,0.9643),(0.0133,0.8796,0.4756)]),
   1768:([(13.97,18.359,-7.8824),(33.46,18.873,-7.6517),(13.97,19.072,-6.8527)],[(607.96,531.65),(632.32,531.94),(607.96,532.93)],
          [(-0.0149,0.8219,-0.5694),(-0.0105,0.8794,-0.4760),(0.0133,0.8796,0.4756)])}
def bary(uv,px,py):
    (u0,v0),(u1,v1),(u2,v2)=uv; A=(u1-u0)*(v2-v0)-(u2-u0)*(v1-v0)
    w1=((px-u0)*(v2-v0)-(u2-u0)*(py-v0))/A; w2=((u1-u0)*(py-v0)-(px-u0)*(v1-v0))/A
    return 1-w1-w2,w1,w2
def texel(tri,x,y,mode='pasm',only=None):
    P,uv,N=T[tri]; w0,w1,w2=bary(uv,x+.5,y+.5)
    p=[w0*P[0][k]+w1*P[1][k]+w2*P[2][k] for k in range(3)]
    if mode=='pasm':  # fS,fT clamped independently, fR=clamp(1-fS-fT)
        s=min(1,max(0,w1)); t=min(1,max(0,w2)); r=min(1,max(0,1-s-t)); c=(r,s,t)
    else:             # sim: c0=clamp(w0), c1=clamp(w1), c2=clamp(1-c0-c1)
        c0=min(1,max(0,w0)); c1=min(1,max(0,w1)); c2=min(1,max(0,1-c0-c1)); c=(c0,c1,c2)
    n=[sum(c[j]*N[j][k] for j in range(3)) for k in range(3)]; nl=math.sqrt(sum(a*a for a in n)); n=[a/nl for a in n]
    tot=[0,0,0]; per={}
    for (name,lx,ly,lz,rad,cr,cg,cb) in lights:
        if only and name not in only: continue
        v=[lx-p[0],ly-p[1],lz-p[2]]; att=2.85*rad
        if max(abs(a) for a in v)>=2*att: continue
        r=math.sqrt(sum(a*a for a in v)); c=sum(v[k]*n[k] for k in range(3))/r
        if c<=0: continue
        f=c/(math.pi*r*r)*att*255
        per[name]=(f*cr,f*cg,f*cb); tot=[tot[0]+f*cr,tot[1]+f*cg,tot[2]+f*cb]
    return p,n,tot,per
if __name__=='__main__':
    for row in (531,532):
        for tri in (1768,1769):
            out=[]
            for x in range(612,634):
                p,n,tot,per=texel(tri,x,row,only=['lmfit011'])
                out.append('%3d'%per.get('lmfit011',(0,0,0))[0])
            print(row,tri,' '.join(out))
