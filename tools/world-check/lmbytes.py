import sys,struct,re
def rd(p):
	f=open(p,'rb'); h=f.read(0x6C); n=struct.unpack_from('<8I',h,0)[3]; e=f.read(n*36); r={}
	for i in range(n):
		b=e[i*36:i*36+36]; w=struct.unpack('<5I',b[16:36]); r[b[:16].split(b'\0')[0].decode('latin1').lower()]=w
	return f,r
fa,ra=rd(sys.argv[1]); fb,rb=rd(sys.argv[2])
worlds=sorted(k[:-4] for k in ra if k.endswith('.wld'))
def get(f,w): f.seek(w[1]); return f.read(w[2])
tot=[0,0]
for wl in worlds:
	pat=re.compile(r'^\d\d\d'+re.escape(wl[3:])+r'\.tga$')
	ks=sorted(k for k in ra if pat.match(k)); kb=sorted(k for k in rb if pat.match(k))
	same=sum(1 for k in ks if k in rb and get(fa,ra[k])==get(fb,rb[k]))
	sb=sum(len(get(fa,ra[k])) for k in ks)
	diffbytes=0
	for k in ks:
		if k in rb:
			a=get(fa,ra[k]); b=get(fb,rb[k]); diffbytes+=sum(1 for x,y in zip(a,b) if x!=y)+abs(len(a)-len(b))
	tot[0]+=same; tot[1]+=len(ks)
	print(f"{wl}\t{same}/{len(ks)}\t{'ALL' if same==len(ks) and len(ks)==len(kb) else ''}\tbytes off {diffbytes} of {sb}")
print("total",tot)
