# mtlcmp.py <our .wld> <designers' .wld> : what the lightmapper reads of a material (flags, shader, tint, area light, two-sided) over triangles paired bit by bit
import sys,struct,collections; import geocmp as G; U=struct.unpack_from
A,B=G.rd2(sys.argv[1]),G.rd2(sys.argv[2]); key=lambda t:tuple(sorted(v[:12] for v in t[3])); D=collections.defaultdict(list); [D[key(t)].append(t) for t in A]; C=collections.Counter()
def f(t):
	c=t[5][:128]; l=t[5][128:]; return dict(tint=tuple(round(x,4) for x in U('<3f',c,68)),area=tuple(round(x,4) for x in U('<4f',c,80)),shader=U('<i',c,8)[0],fl=(t[1]|c[59])&0xE5,two=l[8+16*10+4+1],tex=t[0])
for t in B:
	h=D.get(key(t))
	if not h: C['unpaired']+=1; continue
	q=next((x for x in h if x[0]==t[0]),h[0]); h.remove(q); a,b=f(q),f(t)
	for k in a:
		if a[k]!=b[k]: C[(t[0],k,'designers',b[k],'ours',a[k])]+=1
for k,v in sorted(C.items(),key=lambda z:-z[1])[:40]: print(v,k)
