# sibseq.py <whole .wld> <sibling> <dx,dy,dz> [-v]: each kind of ours (whole triangles) against the sibling's order: how many found, corners the same, rising, and the runs
import sys; sys.path.insert(0,'py'); from sib import *
a,b,mv=sys.argv[1:4]; mv=[float(x) for x in mv.split(',')]; verb='-v' in sys.argv
G=collections.defaultdict(list)
for i,x in enumerate(tris(b)):
	r,k=key(x[4]); G[(x[0],k,tuple(round((x[4][r][c]+mv[c])/4) for c in range(3)))].append((i,r,x[2],x[3]))
def find(x):
	r,k=key(x[4]); p=[x[4][r][c]/4 for c in range(3)]; out=[]
	S=set()
	for q in __import__('itertools').product(*[{round(v),round(v-.1),round(v+.1)} for v in p]): 
		for g in G.get((x[0],k,q),[]): 
			if g[0] not in S: S.add(g[0]); out.append((g[0],(r-g[1])%3,g[2],g[3]))
	return out
L=collections.OrderedDict()
for x in tris(a): L.setdefault((x[2],x[0]),[]).append(find(x))
tot=collections.Counter()
for k,l in L.items():
	h=[g[0] for g in l if g]; n=len(h); up=sum(p[0]<q[0] for p,q in zip(h,h[1:])); cs=sum(any(z[1]==0 for z in g) for g in l if g)
	tot['tris']+=len(l); tot['found']+=n; tot['corner']+=cs; tot['rise']+=up; tot['pairs']+=max(0,n-1)
	runs=[]; 
	for g in l:
		t='x' if g else '-'
		if runs and runs[-1][0]==t: runs[-1][1]+=1
		else: runs.append([t,1])
	if verb: print(k,len(l),'found',n,'corner',cs,'rising',up,'kinds',dict(collections.Counter(g[2] for g in h)),' '.join(t+str(c) for t,c in runs[:12]),'...%d'%len(runs) if len(runs)>12 else '')
print(dict(tot))
