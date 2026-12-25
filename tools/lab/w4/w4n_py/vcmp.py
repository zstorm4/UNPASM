import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'; a,b=(wm.load(W+'vol_%s/%s.ape'%(t,n)) for t in('ret',T))
print([k for k in dir(a) if not k.startswith('_')])
vb={}
for c in a.coll: vb.setdefault(c[4],set()).update(c[5:])
for v,S in vb.items():
	for i in range(max(S)+1):
		try: p,q=wm.pos(a,v,i),wm.pos(b,v,i)
		except Exception as e: break
		if p!=q: print('vb',v,i,[round(x,2) for x in p],[round(x,2) for x in q])
