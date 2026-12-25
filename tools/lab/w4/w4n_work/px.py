import sys,struct,collections
def load(f):
	d=open(f,'rb').read(); W,H,bpp,ds=struct.unpack_from('<HHBB',d,12); n=bpp//8; p=d[18+d[0]:]; return W,H,n,ds&0x20,p
def at(I,x,y): W,H,n,t,p=I; y=y if t else H-1-y; return tuple(p[(y*W+x)*n:(y*W+x)*n+4])
A,B=load('tx/LightMaps/0021multi11.tga'),load('tx29/LightMaps/0021multi11.tga')
for x,y in ((400,176),(400,180),(400,184),(400,187),(545,200),(560,200),(600,390),(900,2),(885,6),(800,300)): print((x,y),at(A,x,y),at(B,x,y))
n=0;C=collections.Counter(); box=[9999,0,9999,0]
for y in range(512):
	for x in range(1024):
		a,b=at(A,x,y),at(B,x,y)
		if a!=b: n+=1; C[(a[:3],b[:3])]+=1
print(n,C.most_common(8))
print('retail below 512',collections.Counter(at(A,x,y) for y in range(512,1024,3) for x in range(0,1024,3)).most_common(4))
print('ALPHA')
D=collections.Counter()
for y in range(512):
	for x in range(1024):
		a,b=at(A,x,y)[3],at(B,x,y)[3]
		if a!=b: D[(a,b)]+=1; box=[min(box[0],x),max(box[1],x),min(box[2],y),max(box[3],y)]
print(D,box); print('retail alpha',collections.Counter(at(A,x,y)[3] for y in range(512) for x in range(1024)).most_common(5))
