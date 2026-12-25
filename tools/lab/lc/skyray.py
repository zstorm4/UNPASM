# skyray.py <sim dir> x y z nx ny nz : each sky direction (27) facing the texel, the triangles crossed in order (distance, texture or object)
import sys,re,math
d=sys.argv[1]; P=list(map(float,sys.argv[2:5])); N=list(map(float,sys.argv[5:8]))
t=open('D:/unpasm-source/Work5/t3/cs/Hemisphere.h').read().split('afIco1[][3] =')[1].split('};')[0]; v=[float(x) for x in re.findall(r'-?[\d.]+(?=f)',t)]; D=[(v[i],v[i+2],v[i+1]) for i in range(0,81,3)]
T=[]
for l in open(d+'/walk.csv').read().split('\n')[1:]:
	f=l.split(',')
	if len(f)>15 and not int(f[4])&0x41 and f[6] not in('18','31') and not (int(f[4])&0xA0)==0x20: T.append((f[3]+' #'+f[0],list(map(float,f[7:16]))))
for l in open(d+'/objx.csv').read().split('\n')[1:]:
	f=l.split(',')
	if len(f)>10: T.append((f[1],list(map(float,f[2:11]))))
def sub(a,b): return (a[0]-b[0],a[1]-b[1],a[2]-b[2])
def cr(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def dt(a,b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
for n,V in enumerate(D):
	c=dt(V,N)
	if c<=0: continue
	H=[]
	for nm,q in T:
		a,b,e=q[:3],q[3:6],q[6:]; e1,e2=sub(b,a),sub(e,a); p=cr(V,e2); g=dt(e1,p)
		if abs(g)<1e-12: continue
		s=sub(P,a); u=dt(s,p)/g
		if u<-1e-4 or u>1+1e-4: continue
		k=cr(s,e1); w=dt(V,k)/g
		if w<-1e-4 or u+w>1+1e-4: continue
		x=dt(e2,k)/g
		if x>1e-3: m=cr(e1,e2); L=math.sqrt(dt(m,m)) or 1; H.append((x,nm,abs(dt(s,m)/L),min(u,w,1-u-w)))
	H.sort(); print(n,tuple(round(x,3) for x in V),'cos %.3f'%c,'PASSES' if not H else ' | '.join('%.1f %s (plane %.2f, in %.3f)'%h for h in H[:5]),len(H))
