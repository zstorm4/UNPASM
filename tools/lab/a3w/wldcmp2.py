# wldcmp2.py <fix> <dep> : recovered .wld files by structure: undrawn tint, index order / corners per material, everything else
import sys,glob,os,struct,collections
A,B=sys.argv[1:3]
def rd(p):
	a=open(p,'rb').read();return a
tot=collections.Counter()
for p in sorted(glob.glob(A+'/*.wld')):
	w=os.path.basename(p);q=B+'/'+w
	if not os.path.exists(q): print(w,'missing');continue
	a,b=rd(p),rd(q)
	if a==b: tot['identical']+=1;print(w,'identical');continue
	if len(a)!=len(b): tot['size']+=1;print(w,'SIZE',len(a),len(b));continue
	d=[i for i in range(len(a)) if a[i]!=b[i]];g=[]
	for i in d:
		if g and i-g[-1][1]<8: g[-1][1]=i
		else: g.append([i,i])
	tint=[x for x in g if x[1]-x[0]==9 and a[x[0]:x[1]+1]==bytes.fromhex('803f0000803f0000803f') and not any(b[x[0]:x[1]+1])]
	tint+= [x for x in g if x not in tint and a[x[0]:x[1]+1].replace(b'\0',b'') in (b'\x80\x3f'*3,) and not any(b[x[0]:x[1]+1])]
	r=[x for x in g if x not in tint];small=[x for x in r if x[1]-x[0]<=11]
	k='tint only' if not r else 'tint + %d other runs (%d bytes)'%(len(r),sum(x[1]-x[0]+1 for x in r))
	tot[k.split(' (')[0] if not r else 'tint + other']+=1;print(w,k,r[:3])
print(tot)
