import gzip,struct,sys,math
def load(p):
    d=gzip.open(p).read(); o=16
    mg,na,nb,nt=struct.unpack_from('<Iiii',d,0); tex=[]
    for i in range(na+nb):
        w,h=struct.unpack_from('<HH',d,o); o+=4; tex.append((w,h,d[o:o+w*h*3])); o+=w*h*3
    tris=[]
    for i in range(nt):
        a,b=struct.unpack_from('<HH',d,o); o+=4
        f=struct.unpack_from('<24f',d,o); o+=96
        tris.append((a,b,f[:12],f[12:18],f[18:24]))
    return tex[:na],tex[na:],tris
def samp(T,u,v):
    w,h,px=T; x=u*w-.5; y=v*h-.5; x0=math.floor(x); y0=math.floor(y); fx=x-x0; fy=y-y0; r=[0,0,0]
    for dy in (0,1):
        for dx in (0,1):
            X=min(max(x0+dx,0),w-1); Y=min(max(y0+dy,0),h-1); wt=(fx if dx else 1-fx)*(fy if dy else 1-fy); i=(Y*w+X)*3
            for c in range(3): r[c]+=wt*px[i+c]
    return r
B=[(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)]
def score(p):
    A,Bt,tris=load(p); s=[0,0,0]; n=0
    for a,b,pos,ua,ub in tris:
        for w in B:
            u1=sum(w[k]*ua[2*k] for k in range(3)); v1=sum(w[k]*ua[2*k+1] for k in range(3))
            u2=sum(w[k]*ub[2*k] for k in range(3)); v2=sum(w[k]*ub[2*k+1] for k in range(3))
            x=samp(A[a],u1,v1); y=samp(Bt[b],u2,v2); n+=1
            for c in range(3): s[c]+=(y[c]-x[c])**2
    r=[math.sqrt(v/n) for v in s]; return len(tris),r,sum(r)/3
for p in sys.argv[1:]:
    t,r,m=score(p); print(p,t,'tris RMS',[round(x,3) for x in r],'score',round(m,3))
