# pagebytes.py <retail> <master> [world] [copy]: bytes off per lightmap page (lmbytes.py's compare, a page a line)
import sys,struct
def rd(p):
	f=open(p,'rb'); n=struct.unpack_from('<8I',f.read(0x6C),0)[3]; e=f.read(n*36); r={}
	for i in range(n):
		b=e[i*36:i*36+36]; r[b[:16].split(b'\0')[0].decode('latin1').lower()]=struct.unpack('<5I',b[16:36])
	return f,r
w=sys.argv[3] if len(sys.argv)>3 else 'we01multi01'; c=sys.argv[4] if len(sys.argv)>4 else w
fa,ra=rd(sys.argv[1]); fb,rb=rd(sys.argv[2]); T=S=E=0; n=0
g=lambda f,x:(f.seek(x[1]),f.read(x[2]))[1]
import re
for k in sorted(x for x in ra if re.match(r'^\d\d\d'+re.escape(w[3:])+r'\.tga$',x)):
	i=int(k[:3])

	n+=1; a=g(fa,ra[k]); kb='%03d%s.tga'%(i,c[3:]); b=g(fb,rb[kb]) if kb in rb else b''
	d=sum(x!=y for x,y in zip(a,b))+abs(len(a)-len(b)); h=(len(a)-128)//16; bl=sum(a[128+16*j:144+16*j]!=b[128+16*j:144+16*j] for j in range(h)); lit=sum(a[128+16*j+8:140+16*j]!=bytes(4)+a[140+16*j:140+16*j] and any(a[136+16*j:144+16*j]) for j in range(h))
	T+=d; S+=len(a); E+=a==b; print(k,len(a),'bytes off',d,'blocks off',bl,'of',lit,'lit (%.1f%%)'%(100*bl/max(1,lit)))
print(w,'pages equal %d of %d, bytes off %d of %d'%(E,n,T,S))
