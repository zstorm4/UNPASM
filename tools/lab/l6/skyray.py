import csv,re,sys,math
P=tuple(float(x) for x in sys.argv[1].split(',')); N=tuple(float(x) for x in sys.argv[2].split(','))
t=open('sim2/Hemisphere.h').read(); 
import collections
b=t[t.index('NUM_VTX_ICO1',t.index('anNumVtx')+1):]; f=[float(x) for x in re.findall(r'(-?\d+\.\d+(?:e-?\d+)?)f?',t[t.index('{',t.index('afIco1')):])]; D=[tuple(f[i:i+3]) for i in range(0,len(f)-2,3)]; print('vectors',len(D),[round(sum(c*c for c in d),2) for d in D[:4]])
D=D[int(sys.argv[3]):int(sys.argv[4])]
T=[]
for r in csv.DictReader(open('sim2/walk.csv')): T.append(('w seg%s mtl%s %s fl%s sh%s two%s'%(r['seg'],r['mtl'],r['tex'],r['flags'],r['shader'],r['two']),[tuple(float(r[c+str(i)]) for c in 'xyz') for i in range(3)]))
sub=lambda a,b:(a[0]-b[0],a[1]-b[1],a[2]-b[2]); dot=lambda a,b:a[0]*b[0]+a[1]*b[1]+a[2]*b[2]; cr=lambda a,b:(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
for d in D:
    c=dot(d,N)
    if c<=0: continue
    H=[]
    for n,(a,b,e) in T:
        e1=sub(b,a); e2=sub(e,a); h=cr(d,e2); k=dot(e1,h)
        if abs(k)<1e-9: continue
        s=sub(P,a); u=dot(s,h)/k
        if u<0 or u>1: continue
        q=cr(s,e1); v=dot(d,q)/k
        if v<0 or u+v>1: continue
        z=dot(e2,q)/k
        if z>0.05: H.append((z,n,tuple(round(P[i]+d[i]*z) for i in range(3)),'front' if dot(cr(e1,e2),d)<0 else 'back'))
    H.sort(); print('dir %.3f %.3f %.3f cos %.2f:'%(*d,c),'OPEN' if not H else ' | '.join('%.0f %s @%s %s'%x for x in H[:4]))
