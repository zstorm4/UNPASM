# mism.py <sim dir> <raw.csv> <tga dir> <world> <amb> <page> <tga 3 digits> : where the simulator's texels are unlike pasm's, by owner triangle (walk place), with the mean difference
import sys,collections; import rawtex as r,tgav,glob,score
sd,raw,td,w=sys.argv[1:5]; amb=list(map(int,sys.argv[5].split(','))); pg=int(sys.argv[6]); M=r.load(sd+'/'+raw); na,nb,S,I,T=score.read(glob.glob('sc/live/%s/lmv/*.lmv'%w)[0]); off=0 if max(M)<na else na
W,H=S[na+pg]; F,cur,src,out=r.bake(M[pg+off],W,H,amb); g=tgav.rd(glob.glob(td+'/'+sys.argv[7]+'*.tga')[0])[2]; C=collections.defaultdict(list)
for k in out:
	p=g(*k)
	if p!=out[k] and k in F: C[M[pg+off][k][2]].append((k,out[k],p))
print(sum(map(len,C.values())),'chart texels in',len(C),'triangles')
W=[l.split(',') for l in open(sd+'/walk.csv').read().split('\n')]
for o,v in sorted(C.items(),key=lambda z:-len(z[1]))[:int(sys.argv[8]) if len(sys.argv)>8 else 12]: print(o,len(v),v[len(v)//2],'mean',[round(sum(b[c]-a[c] for _,a,b in v)/len(v),1) for c in range(3)])
