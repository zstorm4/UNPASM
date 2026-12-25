# lmdiff.py <master> <world[=copy]>... [-max n] : every DXT3 block of a lightmap page unlike retail's: bytes, the 565 end colours, texels whose decoded colour differs,
# and the lit triangles (retail's .lmv walk of LC/sc/live) whose chart covers the block, with their world place.
import sys,struct,re,glob,collections; sys.path.insert(0,'D:/UNPASM/duet'); import score
R='D:/unpasm-source/Original_Sources/retailxbox.mst'
def rd(p):
	f=open(p,'rb'); h=f.read(0x6C); n=struct.unpack_from('<8I',h,0)[3]; e=f.read(n*36); r={}
	for i in range(n):
		b=e[i*36:i*36+36]; w=struct.unpack('<5I',b[16:36]); r[b[:16].split(b'\0')[0].decode('latin1').lower()]=w
	return lambda k:(f.seek(r[k][1]),f.read(r[k][2]))[1], r
def c(v): return ((v>>11)*255//31,((v>>5)&63)*255//63,(v&31)*255//31)
def blk(d,o):
	a,b,t=struct.unpack_from('<HHI',d,o+8); A,B=c(a),c(b); P=[A,B,tuple((2*x+y)//3 for x,y in zip(A,B)),tuple((x+2*y)//3 for x,y in zip(A,B))]
	return a,b,[P[(t>>(2*i))&3] for i in range(16)]
if __name__=='__main__':
	M=sys.argv[1]; mx=int(sys.argv[sys.argv.index('-max')+1]) if '-max' in sys.argv else 40; W=[a for a in sys.argv[2:] if not a.startswith('-') and not a.isdigit()]
	ga,ra=rd(R); gb,rb=rd(M)
	for x in W:
		w,cp=(x.split('=')*2)[:2]; pat=re.compile(r'^\d\d\d'+re.escape(w[3:])+r'\.tga$'); ks=sorted(k for k in ra if pat.match(k)); T=None; f=glob.glob('D:/unpasm-source/Output/meshwork/LC/sc/live/%s/lmv/*.lmv'%w)
		if f: na,nb,S,I,T=score.read(f[0])
		n=0
		for pg,k in enumerate(ks):
			q=k[:3]+cp[3:]+'.tga'
			if q not in rb: print(w,k,'MISSING'); continue
			a,b=ga(k),gb(q)
			if a[:4]+a[11:]==b[:4]+b[11:]: continue
			if len(a)!=len(b): print(w,k,'size',len(a),len(b)); continue
			W0,H0=None,None
			hd=a[:128]; hb=b[:128]; m=next((i for i in range(na) if S[i][0]*S[i][1]==len(a)-128 and i==pg),None) if T else None
			W0,H0=S[pg] if T and pg<na and S[pg][0]*S[pg][1]==len(a)-128 else (int((len(a)-128)**.5),)*2
			D=[o for o in range(128,len(a),16) if a[o:o+16]!=b[o:o+16]]; print('%s %s %dx%d page %d: %d blocks, %d bytes; header %s; alpha %d'%(w,k,W0,H0,pg,len(D),sum(p!=q for p,q in zip(a,b)),'same' if hd[11:]==hb[11:] else [i for i in range(128) if hd[i]!=hb[i]],sum(a[o:o+8]!=b[o:o+8] for o in D)))
			for o in D:
				n+=1
				if n>mx: break
				i=(o-128)//16; bx,by=i%(W0//4),i//(W0//4); a0,a1,A=blk(a,o); b0,b1,B=blk(b,o)
				print('  block %d,%d (texel %d,%d) ends retail %s %s ours %s %s'%(bx,by,bx*4,by*4,c(a0),c(a1),c(b0),c(b1)))
				for j in range(16):
					if A[j]!=B[j]: print('    texel %d,%d retail %s ours %s'%(bx*4+j%4,by*4+j//4,A[j],B[j]))
				if T:
					for ti,(p,_,g,ua,ub) in enumerate(T):
						if p!=pg: continue
						us=[ua[z]*W0 for z in (0,2,4)]; vs=[ua[z]*H0 for z in (1,3,5)]
						if max(us)<bx*4-1 or min(us)>bx*4+5 or max(vs)<by*4-1 or min(vs)>by*4+5: continue
						print('      tri %d uv %s at %s n %s'%(ti,[(round(u,1),round(v,1)) for u,v in zip(us,vs)],[tuple(round(z,1) for z in g[3+3*j:6+3*j]) for j in range(3)],tuple(round(z,2) for z in g[:3])))
