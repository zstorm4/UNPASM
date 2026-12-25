# rawtex.py <sim dir> <raw.csv> <tga dir> <world> <amb r,g,b> [page x y ...] : sim10b's float texels through pasm's gamma, truncation, grow and blur against pasm's own TGAs (texels unlike),
# and for each named texel the 3x3 window's sum (mod the count) with the chart texels in it whose float is nearest a step.
import sys,csv,collections,math,glob,struct; sys.path[:0]=['.','D:/UNPASM/duet']; import tgav
def load(raw):
	M=collections.defaultdict(dict)
	for l in open(raw).read().split('\n')[1:]:
		if not l: continue
		f=l.split(','); 
		if int(f[3])<0: continue
		v=list(map(float,f[4:17])); s=[2.55+v[c]+v[3+c]+v[6+c]+v[10+c] for c in range(3)]; M[int(f[0])][(int(f[1]),int(f[2]))]=(s,v,int(f[3]),f[13])
	return M
def toint(s):
	q=[x/255 for x in s]; m=math.sqrt(sum(x*x for x in q))
	if m>2: q=[x*2/m for x in q]
	return [max(0.,min(1.,x))*255 for x in q]
def bake(P,W,H,amb):
	F={k:toint(v[0]) for k,v in P.items()}; cur={k:tuple(int(x) for x in v) for k,v in F.items()}; src={k:k for k in cur}
	for it in range(9):
		add={}
		for y in range(H):
			for x in range(W):
				if (x,y) in cur: continue
				for n in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)):
					if n in cur: add[(x,y)]=n; break
		new={k:(cur[n],src[n]) for k,n in add.items()}
		for k,(a,b) in new.items(): cur[k]=a; src[k]=b
	out={}
	for (x,y) in cur:
		w=[(max(0,min(W-1,x+i)),max(0,min(H-1,y+j))) for j in (-1,0,1) for i in (-1,0,1)]; w=[n for n in w if n in cur]; f=struct.unpack('f',struct.pack('f',1.0/len(w)))[0]
		out[(x,y)]=tuple(max(int(struct.unpack('f',struct.pack('f',sum(cur[n][c] for n in w)*f))[0]),amb[c]) for c in range(3))
	return F,cur,src,out
if __name__=='__main__':
	sd,raw,td,w=sys.argv[1:5]; amb=list(map(int,sys.argv[5].split(','))); q=list(map(int,sys.argv[6:])); M=load(sd+'/'+raw); na=None
	import score; na,nb,S,I,T=score.read(glob.glob('sc/live/%s/lmv/*.lmv'%w)[0]); off=0 if min(M)<na and max(M)<na else na
	pages=sorted(M); tot=bad=0
	names=sorted(n for n in glob.glob(td+'/*.tga'))
	for lb in pages:
		pg=lb-off; W,H=S[na+pg]
		if q and pg!=q[0]: continue
		F,cur,src,out=bake(M[lb],W,H,amb); best=None
		for n in names:
			a,b,g=tgav.rd(n)
			if (a,b)!=(W,H): continue
			d=[k for k in out if tuple(g(*k))!=out[k]]
			if best is None or len(d)<len(best[0]): best=(d,n)
		tot+=len(out); d,n=best; bad+=len(d); e=collections.Counter(max(abs(x-y) for x,y in zip(tgav.rd(n)[2](*k),out[k])) for k in d); print('page',pg,'%dx%d'%(W,H),'texels',len(out),'unlike pasm',len(d),n[-16:],dict(e))
		for i in range(1,len(q),2):
			x,y=q[i:i+2]; ws=[(max(0,min(W-1,x+a)),max(0,min(H-1,y+b))) for b in (-1,0,1) for a in (-1,0,1)]; ws=[k for k in ws if k in cur]; print(' texel',x,y,'sim',out.get((x,y)),'pasm',tgav.rd(n)[2](x,y))
			for c in range(3): sm=sum(cur[k][c] for k in ws); print('   ','RGB'[c],'sum',sm,'of',len(ws),'mod',sm%len(ws),'needs +',len(ws)-sm%len(ws),' from',{src[k]:('x%d'%sum(src[z]==src[k] for z in ws),round(F[src[k]][c],4)) for k in ws})
	print('all: %d of %d texels unlike pasm'%(bad,tot))
