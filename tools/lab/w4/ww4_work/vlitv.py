# vlit.py <dir retail raw .wld volumes> <dir ours> <world>: vertex-lit world triangles paired by corners and winding (each used once); colour RMS over corners, mean of R, G, B
import sys,glob,os,struct,collections;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work');import wm
A,B,w=sys.argv[1:4]
def faces(p):
	m=wm.load(p);a=m.a;out=[]
	for x in m.mats:
		if x.lms: continue
		for c in x.cl:
			v=m.vbs[c.vb];co=wm.VT[v['inf']][1]
			for t in wm.tris(m,c):
				q=[(tuple(round(f,2) for f in wm.pos(m,c.vb,i)),a[v['o']+i*v['st']+co:v['o']+i*v['st']+co+3]) for i in t]
				k=min(range(3),key=lambda i:q[i][0]);q=q[k:]+q[:k];out.append(((x.layers,)+tuple(z[0] for z in q),[z[1] for z in q]))
	return out
s=n=u=bad=0
for p in sorted(glob.glob(A+'/%s_v*.ape'%w)):
	D=collections.defaultdict(list)
	for k,c in faces(B+'/'+os.path.basename(p)): D[k].append(c)
	for k,c in faces(p):
		if not D.get(k): u+=1;continue
		h=D[k];j=min(range(len(h)),key=lambda j:sum((x-y)**2 for a,b in zip(c,h[j]) for x,y in zip(a,b)) if len(h)>1 else 0);d=h.pop(j)
		e=sum((x-y)**2 for a,b in zip(c,d) for x,y in zip(a,b));s+=e;n+=9;bad+=e>9*4
		if e: print("F",e,k[0],k[1:],[tuple(z) for z in c],[tuple(z) for z in d])
print('%s vertex-lit by face: RMS %.3f over %d faces, %d faces over 2, %d not paired'%(w,(s/max(n,1))**.5,n//9,bad,u))
