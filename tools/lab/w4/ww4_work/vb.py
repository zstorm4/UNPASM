# vb.py <tag> <mesh name>: where the vertices part from retail's: runs of indices, the lists that use them, the collision triangles that do
import sys,os
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n); l=wm.load(W+'vol_%s/%s.ape'%(T,n))
for vb in range(len(r.vbs)):
	k=[i for i in range(min(r.vbs[vb]['n'],l.vbs[vb]['n'])) if wm.vkey(r,vb,i)!=wm.vkey(l,vb,i)]
	if not k: print('vb',vb,r.vbs[vb]['n'],'same'); continue
	runs=[];s=p=k[0]
	for i in k[1:]+[10**9]:
		if i-p>8: runs.append((s,p)); s=i
		p=i
	print('vb',vb,r.vbs[vb]['n'],l.vbs[vb]['n'],'differ',len(k),'runs',runs[:20])
	for s,e in runs[:12]:
		for m,nm in((r,'ret'),(l,'our')):
			u=[]
			for mi,x in enumerate(m.mats):
				for ci,c in enumerate(x.cl):
					if c.vb!=vb: continue
					t=[q for q in wm.tris(m,c)]; 
					for _,ix in wm.seqs(m,c):
						if any(s<=q<=e for q in ix): u.append('%d.%d %s'%(mi,ci,x.layers)); break
			co=[z for z in m.coll if z[4]==vb and any(s<=q<=e for q in z[5:8])]
			print('  ',nm,(s,e),'lists',sorted(set(u))[:6],'coll tris',len(co),'first',wm.pos(m,vb,s))
# collision packets: order by (tree is flattened) node, packet
same=sum(a==b for a,b in zip(r.coll,l.coll)); print('coll tris',len(r.coll),len(l.coll),'same',same)
q=[i for i,(a,b) in enumerate(zip(r.coll,l.coll)) if a!=b][:6]
for i in q: print('  ',i,r.coll[i],l.coll[i],[tuple(round(v,1) for v in wm.pos(m,z[4],z[5])) for m,z in((r,r.coll[i]),(l,l.coll[i]))])
