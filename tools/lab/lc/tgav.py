# tgav.py <tga> x0 y0 x1 y1 : pasm's own lightmap pixels before the DXT coder, R,G,B a texel (top row first)
import sys,struct
def rd(p):
	t=open(p,'rb').read(); W,H=struct.unpack_from('<2H',t,12); bp=t[16]//8; o=18+t[0]; up=not t[17]&0x20
	return W,H,lambda x,y:tuple(t[o+((H-1-y if up else y)*W+x)*bp+2-c] for c in range(3))
if __name__=='__main__':
	W,H,g=rd(sys.argv[1]); a=list(map(int,sys.argv[2:6])); print(W,H,'x',a[0],'..',a[2])
	for y in range(a[1],a[3]+1): print('%4d '%y,' '.join('%3d,%3d,%3d'%g(x,y) for x in range(a[0],a[2]+1)))
