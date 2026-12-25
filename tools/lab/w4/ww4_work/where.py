# where.py <dump a> <dump b>: where on the map the squared error against retail grew
import sys,collections
def rd(p):
	D={}
	for l in open(p):
		q=l.rstrip().split(',')
		try: v=[float(z) for z in q[1:]]
		except ValueError: continue
		D[tuple(v[:6])]=(v[6:9],v[9:12])
	return D
a,b=rd(sys.argv[1]),rd(sys.argv[2]); K=[k for k in a if k in b]; e=lambda t:sum((x-y)**2 for x,y in zip(*t))/3
A=sum(e(a[k]) for k in K); B=sum(e(b[k]) for k in K); print(len(a),len(b),len(K),(A/len(K))**.5,(B/len(K))**.5)
G=collections.defaultdict(lambda:[0,0,0,0]); H=collections.Counter()
for k in K:
	d=e(b[k])-e(a[k]); g=G[tuple(int(k[i]//100)*100 for i in(3,4,5))]; g[0]+=d; g[1]+=1; g[2]+=sum(b[k][1])/3-sum(a[k][1])/3; g[3]+=e(a[k])
	H['same' if a[k][1]==b[k][1] else 'other colour']+=1; H['worse' if d>0 else 'better' if d<0 else 'even']+=1; H['net of |d|>100' ]+=d if abs(d)>100 else 0; H['net of |d|<=100']+=d if abs(d)<=100 else 0
print(dict(H),'net',B-A)
for c,g in sorted(G.items(),key=lambda t:-abs(t[1][0]))[:16]: print(c,'net %.0f (%.0f%%) samples %d, ours brighter by %.2f, was %.0f'%(g[0],100*g[0]/(B-A),g[1],g[2]/g[1],g[3]))
if len(sys.argv)>3:
	T=collections.defaultdict(list)
	for k in K:
		d=e(b[k])-e(a[k])
		if abs(d)>150: T[k[:3]+(round(k[4]),)].append((d,k,a[k],b[k]))
	for n,L in sorted(T.items(),key=lambda t:-abs(sum(z[0] for z in t[1])))[:14]:
		print('normal',n[:3],'y',n[3],'net %.0f in %d samples'%(sum(z[0] for z in L),len(L)))
		for d,k,p,q in sorted(L,key=lambda z:-abs(z[0]))[:3]: print('   at',k[3:],'retail',p[0],'live',p[1],'ours',q[1],round(d))
