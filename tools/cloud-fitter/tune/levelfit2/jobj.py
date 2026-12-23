# jobj.py <data file> [<base data file>]: placed-object vertex colours from the lamps (unshadowed pasm direct: cos/(pi d^2) x 2.85 r, box cut at 5.7 r,
# spots' cone), compared with pasm r46-b's baked object colours; with a base file, the predicted change of the objects measure (vrdiff RMS)
import sys,numpy as np,csv
R=list(csv.DictReader(open('/home/user/work/we02/swarm/lampK/objs_r44b.csv')))
P=np.array([[float(r[k]) for k in 'xyz'] for r in R]); N=np.array([[float(r['n'+k]) for k in 'xyz'] for r in R]); N/=np.linalg.norm(N,axis=1)[:,None]
A=np.array([[float(r['a'+c]) for c in 'RGB'] for r in R]); B=np.array([[float(r['b'+c]) for c in 'RGB'] for r in R]); W=np.array([float(r['aN']) for r in R])
def lamps(f):
    out=[]
    for l in open(f).read().split('\n')[1:]:
        if not l.strip() or l.startswith('#'): continue
        a=l.split(' ')
        if a[1] not in ('0','1'): continue
        out.append(a)
    return out
def light(a):
    t=int(a[1]); p=np.array(a[2:5],float); d=np.array(a[5:8],float); r=float(a[8]); c=np.array(a[9:12],float)*float(a[12])
    pr=r if 1/(r*r)>1e-5 else 500.; att=2.85*pr*(20 if t==0 else 1)
    v=p-P; dist=np.linalg.norm(v,axis=1); cos=(v*N).sum(1)/dist; f=np.where(cos>0,cos/(np.pi*dist**2),0)*att
    f[(np.abs(v)>=2*att).any(1)]=0
    if t==0:
        dn=d/np.linalg.norm(d); fas=-(v@dn)/dist; co=np.cos(float(a[14])*.5); ci=np.cos(float(a[13])*.5); S=(fas-co)/(ci-co if ci!=co else 1e-30)
        f=np.where((fas>0)&(S>0),f*np.minimum(S,1),0)
    return f[:,None]*c[None,:]*255
def total(f):
    L={a[0]:a for a in lamps(f)}; return L,{n:light(a) for n,a in L.items()}
def sat(v):
    c=(v+2.55)/255.; m=np.sqrt((c**2).sum(1)); g=np.where(m>2,2/np.maximum(m,1e-9),1.); return np.clip(c*g[:,None],0,1)*255
def rms(x): return np.sqrt((((x-A)**2).mean(1)*W).sum()/W.sum()) if False else np.sqrt(((x-A)**2).mean(1).mean())
L,C=total(sys.argv[1]); tot=sum(C.values())+16
print('model vs pasm r46-b object colours: mean |d| %.2f (pasm vs retail RMS %.2f)'%(np.abs(np.clip(tot,0,255)-B).mean(),rms(B)))
if len(sys.argv)>2:
    L0,C0=total(sys.argv[2]); d=np.zeros_like(B); ch=[]
    for n in L:
        if L[n]!=L0[n]:
            dd=C[n]-C0[n]; d+=dd
            if np.abs(dd).max()>0.05: ch.append((n,np.abs(dd).max()))
    nb=np.clip(np.round(B+d),0,255)
    print('objects: max vertex change %.2f; RMS vs retail %.3f -> %.3f; lamps that reach the objects: %s'%(np.abs(d).max(),rms(B),rms(nb),' '.join('%s(%.2f)'%c for c in sorted(ch,key=lambda c:-c[1])[:12])))
