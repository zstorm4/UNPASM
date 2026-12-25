import sys,os,glob,collections
src=open('../a3w/work/vlit.py').read().split('s=n=u=bad=0')[0]; sys.argv=['x','../wld/vol_ret','tmp/v9/vb','we09multi09']; exec(src)
sys.path.insert(0,'../w5/py'); import wldsrc
def srcf(p):
	D={}
	for s in wldsrc.load(p):
		import struct
		for m in s.mats:
			for i in range(m.first,m.first+m.num,3):
				P=[tuple(round(x,2) for x in struct.unpack('<3f',s.pos[j])) for j in s.ix[i:i+3]]; D[tuple(sorted(P))]=(m.fl,[tuple(round(c*255) for c in s.rgba[j][:3]) for j in s.ix[i:i+3]])
	return D
A_=srcf(sys.stdin.readline().strip()); B_=srcf('../w2g/srcG/we09multi09.wld')
agg=collections.defaultdict(lambda:[0,0,0,0])
for p in sorted(glob.glob('../wld/vol_ret/we09multi09_v*.ape')):
	b=os.path.basename(p); X=[collections.defaultdict(list) for _ in range(2)]
	for d,x in zip(('tmp/v9/vb','tmp/v9/vf'),X):
		for k,c in faces(d+'/'+b): x[k].append(c)
	for k,c in faces(p):
		if not X[0].get(k) or not X[1].get(k): continue
		e=[sum((x-y)**2 for a,q in zip(c,h[k][0]) for x,y in zip(a,q)) for h in X]; t=tuple(sorted(k[1:])); f=(A_.get(t,(None,))[0],B_.get(t,(None,))[0]); g=agg[(k[0],f)]; g[0]+=1; g[1]+=e[0]; g[2]+=e[1]
T=sum(9*g[0] for g in agg.values())
for k,g in sorted(agg.items(),key=lambda z:-abs(z[1][2]-z[1][1]))[:12]: print(k,'faces %d sq live %.0f gate %.0f'%tuple(g[:3]))
print((sum(g[1] for g in agg.values())/T)**.5,(sum(g[2] for g in agg.values())/T)**.5)
print('--- terr_met09')
C=collections.defaultdict(collections.Counter)
for p in sorted(glob.glob('../wld/vol_ret/we09multi09_v*.ape')):
	b=os.path.basename(p); O=collections.defaultdict(list)
	for k,c in faces('tmp/v9/vf/'+b): O[k].append(c)
	for k,c in faces(p):
		if k[0]!='terr_met09': continue
		t=tuple(sorted(k[1:])); f=(A_.get(t,(None,))[0],B_.get(t,(None,))[0])
		for x in c: C[f][tuple(x[::-1])]+=1
		if f==(68,196) and O.get(k) and len(C['s'])<8: C['s'][(b,k[1],tuple(tuple(x[::-1]) for x in c),tuple(tuple(x[::-1]) for x in O[k][0]))]+=1
for f in C: print(f,len(C[f]),C[f].most_common(8))
