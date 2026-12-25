import sys,struct,collections
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n); l=wm.load(W+'vol_%s/%s.ape'%(T,n))
for vb in range(len(r.vbs)):
	def rec(m):
		v=m.vbs[vb]; return [m.a[v['o']+i*v['st']:v['o']+(i+1)*v['st']] for i in range(v['n'])]
	R,L=rec(r),rec(l); 
	nc,cc,t,tc=wm.VT[r.vbs[vb]['inf']]
	def key(b,c): return b[:12]+(b[t:t+8*tc] if t else b'')+(b[12:16] if c else b'')
	for c in (0,1):
		a=collections.Counter(key(b,c) for b in R); d=collections.Counter(key(b,c) for b in L)
		x=list((d-a).elements()); y=list((a-d).elements()); print('vb',vb,'colour' if c else 'pos uv','only ours',len(x),'only retail',len(y))
		for q in x[:4]: print('   ours',[round(z,5) for z in struct.unpack_from('<3f',q,0)],q[12:].hex())
		for q in y[:4]: print('   ret ',[round(z,5) for z in struct.unpack_from('<3f',q,0)],q[12:].hex())
