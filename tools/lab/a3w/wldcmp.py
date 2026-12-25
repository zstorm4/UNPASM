# wldcmp.py <dir a> <dir b> : recovered .wld files byte for byte; what differs, by record field (materials 1692 B, verts 188 B, indices)
import sys,glob,os,struct,collections
A,B=sys.argv[1:3];same=[];n=0
for p in sorted(glob.glob(A+'/*.wld')):
	w=os.path.basename(p);q=B+'/'+w
	if not os.path.exists(q): print(w,'MISSING in',B);continue
	a=open(p,'rb').read();b=open(q,'rb').read();n+=1
	if a==b: same.append(w);continue
	if len(a)!=len(b): print(w,'size',len(a),len(b),'first diff',next(i for i in range(min(len(a),len(b))) if a[i]!=b[i]));continue
	d=[i for i in range(0,len(a)&~3,4) if a[i:i+4]!=b[i:i+4]]
	c=collections.Counter((a[i:i+4].hex(),b[i:i+4].hex()) for i in d);print(w,len(d),'words; first',d[0],c.most_common(4))
print(len(same),'of',n,'identical')
