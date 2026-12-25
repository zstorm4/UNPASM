# blkinv.py <master> <page name> <tga of that page> : for each block unlike retail's, which small changes of pasm's 8-bit texels give retail's block byte for byte
# (pasm's own nvDXT, simx/dxt/dxtc.exe): first one texel one channel +-1..3, then one texel all channels, then pairs of texels +-1.
import sys,struct,subprocess,os,itertools; sys.path.insert(0,'.'); import lmdiff,tgav
X=r'D:\unpasm-source\Instances\w1\work\simx\dxt\dxtc.exe'
def comp(blocks):
	# each block: 16 (r,g,b) -> its 16 DXT3 bytes; tiles of one 512-wide TGA
	n=len(blocks); W=512; H=4*((n+127)//128); H=max(4,1<<(H-1).bit_length()); px=bytearray(W*H*4)
	for i,b in enumerate(blocks):
		bx,by=(i%128)*4,(i//128)*4
		for j,(r,g,bl) in enumerate(b): o=((by+j//4)*W+bx+j%4)*4; px[o:o+4]=bytes((bl,g,r,255))
	t=struct.pack('<BBBHHBHHHHBB',0,0,2,0,0,0,0,0,W,H,32,0x20)+bytes(px); open('tmp_b.tga','wb').write(t)
	subprocess.run([X,'tmp_b.tga','tmp_b.bin']+ARG,check=True,stdout=subprocess.DEVNULL); o=open('tmp_b.bin','rb').read(); return [o[i*16:i*16+16] for i in range(n)]
ARG=[]
if __name__=='__main__':
	ga,_=lmdiff.rd(lmdiff.R); gb,_=lmdiff.rd(sys.argv[1]); k=sys.argv[2]; src=sys.argv[4] if len(sys.argv)>4 else k; a,b=ga(k),gb(src); W,H,g=tgav.rd(sys.argv[3]); assert len(a)==128+W*H
	bl=lambda i:[g((i%(W//4))*4+j%4,(i//(W//4))*4+j//4) for j in range(16)]
	N=(len(a)-128)//16; all_=comp([bl(i) for i in range(N)]); same=sum(all_[i]==b[128+i*16:144+i*16] for i in range(N)); print('coder check: %d of %d blocks of our page come out of our TGA'%(same,N))
	for i in range(N):
		w=a[128+i*16:144+i*16]
		if w==b[128+i*16:144+i*16]: continue
		B=bl(i); print('block',i%(W//4),i//(W//4),'texel origin',i%(W//4)*4,i//(W//4)*4,'ours from TGA' if all_[i]==b[128+i*16:144+i*16] else 'NOT from TGA'); V=[]
		for j in range(16):
			for c in range(3):
				for d in (-3,-2,-1,1,2,3): V.append(((j,c,d),))
			for d in (-2,-1,1,2): V.append(tuple((j,c,d) for c in range(3)))
		def ap(v):
			q=[list(x) for x in B]
			for j,c,d in v: q[j][c]=max(0,min(255,q[j][c]+d))
			return [tuple(x) for x in q]
		R=comp([ap(v) for v in V]); hit=[v for v,r in zip(V,R) if r==w]; print('  single:',hit[:24])
		if not hit:
			S=[(j,c,d) for j in range(16) for c in range(3) for d in (-1,1)]; V=[(p,q) for p,q in itertools.combinations(S,2) if p[:2]!=q[:2]]; R=comp([ap(v) for v in V]); hit=[v for v,r in zip(V,R) if r==w]; print('  pairs:',len(hit),hit[:12])
