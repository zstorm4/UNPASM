# mis2.py <sim> <raw> <tga dir> <world> <amb> <page> <3 digits> : chart-interior texels unlike pasm, listed with owner and values
import sys,glob; import rawtex as r,tgav,score
sd,raw,td,w=sys.argv[1:5]; amb=list(map(int,sys.argv[5].split(','))); pg=int(sys.argv[6]); M=r.load(sd+'/'+raw); na,nb,S,I,T=score.read(glob.glob('sc/live/%s/lmv/*.lmv'%w)[0]); off=0 if max(M)<na else na; W,H=S[na+pg]
F,cur,src,out=r.bake(M[pg+off],W,H,amb); g=tgav.rd(glob.glob(td+'/'+sys.argv[7]+'*.tga')[0])[2]
G=[['.']*W for _ in range(H)]
for k in out:
	p=g(*k); d=p[0]-out[k][0]; G[k[1]][k[0]]=(' ' if k not in F else '·') if p==out[k] else '+' if d>0 else '-' if d<0 else 'o'
for y in range(H):
	s=''.join(G[y]); 
	if any(c in s for c in '+-o'): print('%3d %s'%(y,s[:int(sys.argv[8]) if len(sys.argv)>8 else 128]))
