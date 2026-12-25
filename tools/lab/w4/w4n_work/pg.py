import sys,struct
d=open(sys.argv[1],'rb').read(); idl,_,ty=d[0],d[1],d[2]; W,H,bpp,ds=struct.unpack_from('<HHBB',d,12); n=bpp//8; print(W,H,bpp,ty,hex(ds)); p=d[18+idl:]
assert ty==2; top=ds&0x20
row=lambda y:p[(y if top else H-1-y)*W*n:((y if top else H-1-y)+1)*W*n]
G=[[0]*(W//32) for _ in range(H//32)]; import collections; cols=collections.Counter()
C=collections.Counter(p[i:i+3] for i in range(0,len(p)-3,n*7)); bg=C.most_common(3); print([(tuple(c),k) for c,k in bg]); b0=bg[0][0]
for y in range(H):
	r=row(y)
	for x in range(W):
		q=r[x*n:x*n+3]
		if any(abs(u-v)>8 for u,v in zip(q,b0)): G[y//32][x//32]+=1
for y,g in enumerate(G): print('%4d'%(y*32),' '.join('%3d'%(v*100//1024) for v in g))
