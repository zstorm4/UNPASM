# likecopy.py <in> <world> <kind> <out> [lead]: every copy of an object in the order its lead copy has now
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); import tie,subprocess; from copies import *
d,w,k,out=sys.argv[1:5]; lead=int(sys.argv[5]) if len(sys.argv)>5 else 0; T,U,cls=tie.classes(d+'/'+w+'.wld',int(k)); N=len(T); o=list(range(N)); n=0
print('classes',[(len(r),len(m)+1) for r,m in cls])
for r,ms in cls:
	maps=[{a:a for a in r}]+ms
	if len(maps)<2: continue
	L=maps[lead%len(maps)]; seq=sorted(r,key=lambda a:L[a])
	for c,m in enumerate(maps):
		sl=sorted(m.values()); new=[m[a] for a in seq]; n+=sum(x!=y for x,y in zip(sl,new)); ce=[round(sum(sum(p[e] for p in T[z])/3 for z in sl)/len(sl)) for e in range(3)]
		if len(r)>20: print('  copy',c,len(sl),'centre',ce,'moved',sum(x!=y for x,y in zip(sl,new)))
		for s,z in zip(sl,new): o[s]=z
print(n,'moved'); open('x/lc.o','w').write('\n'.join('%d\t0'%i for i in o)); subprocess.run([sys.executable,'-I','py/putord.py',d,w,k,'x/lc.o',out],check=True)
