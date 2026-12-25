# permt.py <world> <box> <walk> <objs> <mode> <runs> : other trees over the same triangles: mode shuf (triangles in each placement shuffled), inst (placements shuffled), add (n far non-blocking triangles)
import sys,random; sys.argv_=sys.argv; mode,runs=sys.argv[5],int(sys.argv[6]); sys.argv=sys.argv[:5]+['mesh']
src=open('permo.py').read().split("B=run(R)")[0]; exec(src)
B=run(R); print('base',len(B),flush=True); I=[]; G={}
for l in R:
	k=l.split(',')[1]
	if k not in G: G[k]=[]; I.append(k)
	G[k].append(l)
for s in range(runs):
	r=random.Random(s)
	if mode=='shuf': q=[]; [q.extend(r.sample(G[k],len(G[k]))) for k in I]
	elif mode=='inst': q=[l for k in r.sample(I,len(I)) for l in G[k]]
	else:
		q=list(R); n=r.choice((1,5,20,100,400,1500)); c=[r.uniform(-250,150),r.uniform(-30,100),r.uniform(-250,500)]
		for i in range(n): p=[c[0]+r.uniform(-9,9),c[1]+r.uniform(-9,9),c[2]+r.uniform(-9,9)]; q.append('-1,!objX dummy,'+','.join('%.6f'%(x+d) for dx in ((0,0,0),(1,0,0),(0,1,0)) for x,d in zip(p,dx))+',-1,-1,-1')
	S=run(q); print(mode,s,(n,[round(x) for x in c]) if mode=='add' else '','fixed',sorted(B-S),'broken',len(S-B),sorted(S-B)[:5],flush=True)
