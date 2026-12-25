import sys,os,glob,collections
src=open('../a3w/work/vlit.py').read().split('s=n=u=bad=0')[0]; sys.argv=['x','a','b','w']; exec(src)
L=[]
for p in sorted(glob.glob('../wld/vol_ret/wedmmines03_v*.ape')):
	b=os.path.basename(p); X=collections.defaultdict(list)
	for k,c in faces('tmp/v10/vf/'+b): X[k].append(c)
	for k,c in faces(p):
		if X.get(k): L.append((min(sum((x-y)**2 for a,q in zip(c,d) for x,y in zip(a,q)) for d in X[k]),b[12:15],k,[tuple(z[::-1]) for z in c],[tuple(z[::-1]) for z in X[k][0]]))
L.sort(key=lambda z:-z[0]); print(sum(z[0] for z in L)); 
for z in L[:8]: print(z)
print(collections.Counter((z[1],z[2][0]) for z in L if z[0]>36))
