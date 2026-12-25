import sys;sys.path.insert(0,'.');import wm
n=sys.argv[1];r=wm.load('ret/%s.ape'%n);l=wm.load('live/%s.ape'%n)
f=lambda m:[(x.shader[2],x.layers,sum(len(wm.tris(m,c)) for c in x.cl),len(x.cl),x.key.hex(),x.lms and x.lms[0][0],x.cl[0].vb,min(min(t) for t in wm.tris(m,x.cl[0])) if wm.tris(m,x.cl[0]) else -1) for x in m.mats]
a,b=f(r),f(l)
for i in range(max(len(a),len(b))): print(i,a[i] if i<len(a) else '',' || ',b[i] if i<len(b) else '','' if i<len(a) and i<len(b) and a[i][:3]==b[i][:3] else '  <<<')
