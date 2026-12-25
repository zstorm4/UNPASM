# bounce.py <res.csv>: retail - model on the texels the shooter reaches, over the shooter's form factor (raw_ns bF): the bounce strength each texel asks for
import sys,math
F={}
f=open('sky1/raw_ns.csv'); next(f)
for l in f:
    q=l.split(',')
    if float(q[13])>0: F[(int(q[0])-21,int(q[1]),int(q[2]))]=float(q[13])
R=[]
f=open(sys.argv[1]); next(f)
for l in f:
    p=l.split(','); k=(int(p[0]),int(p[1]),int(p[2]))
    if k in F and max(map(int,p[12:15]))<247: R.append((F[k],[int(p[12+i])-int(p[9+i]) for i in range(3)],tuple(float(v) for v in p[3:9])))
print('texels reached',len(R),'largest form factors',[round(x[0]*1e6) for x in sorted(R,reverse=True)[:3]],'e-6')
def med(v): v=sorted(v); return v[len(v)//2]
for lo,hi in ((3e-4,1),(1.5e-4,3e-4),(1e-4,1.5e-4),(6e-5,1e-4),(3e-5,6e-5),(1.5e-5,3e-5)):
    q=[r for r in R if lo<=r[0]<hi]
    if len(q)<20: continue
    s=[[r[1][c]/r[0] for r in q] for c in range(3)]; fl=[r for r in q if r[2][4]>.9 and r[2][1]<22]
    print('F %.0e..%.0e: %6d texels, bounce asked %s  quartiles G %s | floor y21 only (%d): %s'%(lo,hi,len(q),'/'.join('%.0f'%med(v) for v in s),[round(sorted(s[1])[int(len(q)*k)]) for k in(.25,.75)],len(fl),'/'.join('%.0f'%med([r[1][c]/r[0] for r in fl]) for c in range(3)) if len(fl)>10 else '-'))
