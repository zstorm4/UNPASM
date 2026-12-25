# undal.py <whole .wld> <world> <kind>...: undrawn kinds' corner alphas, from the bytes of the vertices pasm cut (the sum of two corners')
import sys,struct,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; Pc=wldsrc.load('D:/unpasm-source/Output/meshwork/w3m/h1/%s.wld'%sys.argv[2]); Eq=collections.Counter(); seen=set()
for k in map(int,sys.argv[3:]):
	t=s.mats[k]; tex=t.raw[8:24].split(b'\0')[0]; V={}
	for q in Pc:
		if q.name=='kinds': continue
		for m in q.mats:
			if m.raw[8:24].split(b'\0')[0]!=tex: continue
			for i in q.ix[m.first:m.first+m.num]: V.setdefault((struct.unpack('<3f',q.pos[i]),tuple(round(c,3) for c in struct.unpack('<2f',q.uv[i][:8]))),set()).add(round(q.rgba[i][3]*255))
	for z in range(t.num//3):
		ix=s.ix[t.first+3*z:t.first+3*z+3]; P=[struct.unpack('<3f',s.pos[i]) for i in ix]; A=[round(s.rgba[i][3]*255) for i in ix]
		for e in range(3):
			p,q=P[e],P[(e+1)%3]; d=[q[c]-p[c] for c in range(3)]; L=sum(x*x for x in d)
			U0=struct.unpack('<2f',s.uv[ix[e]][:8]); U1=struct.unpack('<2f',s.uv[ix[(e+1)%3]][:8])
			for (v,uv),bs in V.items():
				w=[v[c]-p[c] for c in range(3)]; u=sum(x*y for x,y in zip(w,d))/L
				if .001<u<.999 and math.dist(v,[p[c]+u*d[c] for c in range(3)])<.004 and all(abs(U0[c]+u*(U1[c]-U0[c])-uv[c])<.01 for c in range(2)):
					for b in bs: Eq[(tuple(sorted((A[e],A[(e+1)%3]))),b)]+=1
print('corners',collections.Counter(round(s.rgba[i][3]*255) for k in map(int,sys.argv[3:]) for i in s.ix[s.mats[k].first:s.mats[k].first+s.mats[k].num]).most_common(20))
for (e,b),n in sorted(Eq.items()): print(e,'->',b,'x%d'%n,'sum of bytes',sum(e)%256)
