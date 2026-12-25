import sys
exec(open('py/dome.py').read().split("if __name__")[0])
n,mi,tol=sys.argv[1],int(sys.argv[2]),float(sys.argv[3]);m=wm.load('../ret_raw/%s.ape'%n);x=m.mats[mi];c=x.cl[0];vb=c.vb;tr=wm.tris(m,c)
want=struct.unpack('<3f',x.avg);reps=[];rep={}
def R_(p):
	if p not in rep:
		q=next((r for r in reps if sum((r[k]-p[k])**2 for k in range(3))<tol*tol),None)
		if q is None: reps.append(p);q=p
		rep[p]=q
	return rep[p]
P={i:wm.pos(m,vb,i) for q in tr for i in q};T=[tuple(R_(P[i]) for i in q) for q in tr];print(len(T),'places',len(reps),len(set(P.values())))
cnt=collections.Counter(p for q in T for p in q);k=max(cnt.values());pole=max(cnt,key=cnt.get);r=rings(T,pole);print('valence',k,'rings',r and (len(r[0]),len(r[1])))
if not r: sys.exit()
R,rest=r;N=k;at={pole:(-1,0)}
for i,r_ in enumerate(R):
	for j,p in enumerate(r_): at[p]=(i,j)
idx=sorted(P);print(' '.join('%d.%d'%at[rep[P[i]]] for i in idx))
