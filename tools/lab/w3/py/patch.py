# patch.py <in> <world> <kind> <group size> <out> [v]: a loft made of patches (8 triangles round one point): each patch's triangles in one order (the one most patches have now), the patches by where their middle stands
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from uvmap import *; import subprocess
d,w,k,n,out=sys.argv[1:6]; T,U,G=groups(d+'/'+w+'.wld',int(k)); N=len(T); g=next(sorted(g) for g in G if len(g)==int(n)); rk=lambda p:tuple(round(c,1) for c in p); V=collections.defaultdict(set)
for z in g:
	for p in T[z]: V[rk(p)].add(z)
# centres: a point whose triangles make 8 with every corner's: those round it cover the group without overlap
ce=[]; left=set(g)
for p in sorted(V,key=lambda p:-len(V[p])):
	if len(V[p]&left)==len(V[p]) and len(V[p])>=(8 if len(sys.argv)<7 else int(sys.argv[6])): ce.append(p); left-=V[p]
print(len(ce),'patches of',collections.Counter(len(V[p]) for p in ce),'left',len(left))
sg=lambda x:0 if abs(x)<.004 else 1 if x>0 else -1; Pn=[]; seqs=collections.Counter()
for p in ce:
	zs=sorted(V[p]); m={}
	for z in zs:
		c=next(i for i in range(3) if rk(T[z][i])==p); u0=U[z][c]; m[z]=tuple((sg(u[0]-u0[0]),sg(u[1]-u0[1])) for u in U[z])
	seqs[tuple(m[z] for z in zs)]+=1; Pn.append((sum(zs)/len(zs),zs,m))
print('orders seen',[c for _,c in seqs.most_common(6)]); best=list(seqs.most_common(1)[0][0]); ok=all(sorted(m.values())==sorted(best) for _,_,m in Pn); print('same shapes in all',ok)
if ok:
	Pn.sort(); new=[z for _,zs,m in Pn for z in sorted(zs,key=lambda z:best.index(m[z]))]+sorted(left); it=iter(new); st=set(g); a=g[0]
	o=[z for z in range(N) if z<a and z not in st]+new+[z for z in range(N) if z>a and z not in st]; open('x/pt.o','w').write('\n'.join('%d\t0'%i for i in o)); subprocess.run([sys.executable,'-I','py/putord.py',d,w,k,'x/pt.o',out],check=True)
else: print([ (len(set(m.values()))) for _,_,m in Pn][:12])
