# loft3.py <in> <we09multi09> <out> <kind>:<sibling object>.<material> ... [order=...]: tubes with the sibling's grid of texture coordinates (stretched): each in the sibling's order; the tubes by where they stand, or in the order told
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from uvmap import *; import subprocess
P=load('D:/unpasm-source/Original_Sources/worlds/werrreactr1.wld'); d,w,out=sys.argv[1:4]; cur=d
def cl(xs,e=.006):
	xs=sorted(xs); o=[xs[0]]
	for x in xs:
		if x-o[-1]>e: o.append(x)
	return o
def grid(L):
	us=cl([u for _,W in L for u,v in W]); vs=cl([v for _,W in L for u,v in W]); ix=lambda s,x:min(range(len(s)),key=lambda i:abs(s[i]-x)); return len(us),len(vs),{z:tuple((ix(us,u),ix(vs,v)) for u,v in W) for z,W in L}
for a in sys.argv[4:]:
	k,o=a.split(':'); o,_,od=o.partition('='); ob,mt=map(int,o.split('.')); part=next(v for q,v in P.items() if q[0]==ob and q[1]==mt); nu,nv,g0=grid(part); seq={m:i for i,(z,m) in enumerate(sorted(g0.items()))}
	T,U,G=groups(cur+'/'+w+'.wld',int(k)); G.sort(key=lambda g:sum(g)/len(g)); new=[]; bad=0; G=[G[int(i)] for i in od.split(',')] if od else G
	for g in G:
		a_,b_,m=grid([(z,U[z]) for z in g])
		if (a_,b_)!=(nu,nv): print('another grid',a_,b_); new+=[(z,0) for z in sorted(g)]; continue
		R=[]
		for z in g:
			c=next(((seq[m[z][r:]+m[z][:r]],r) for r in range(3) if m[z][r:]+m[z][:r] in seq),None)
			if c is None: bad+=1; c=(9999,0)
			R.append((c[0],z,c[1]))
		R.sort(); print('kind',k,'tube',len(g),'centre',[round(sum(sum(p[e] for p in T[z])/3 for z in g)/len(g)) for e in range(3)],'begun elsewhere',sum(1 for r in R if r[2])); new+=[(z,r) for _,z,r in R]
	print('no place',bad); open('x/lf.o','w').write('\n'.join('%d\t%d'%q for q in new)); subprocess.run([sys.executable,'-I','py/putord.py',cur,w,k,'x/lf.o',out],check=True); cur=out
