# why.py <folder> <a> <b>...: pairs a b: a shortest way by which the links (and quads) have a before b
import sys,collections,subprocess,os; os.chdir('D:/unpasm-source/Output/meshwork/w3m'); d=sys.argv[1]
if d!='-':
	subprocess.run([sys.executable,'-I','py/glue2.py',d,'we14multi14','55','x/why'],capture_output=True)
A=collections.defaultdict(set)
for l in open('x/gl.txt'): a,b=map(int,l.split()); A[a].add(b)
M={}
for l in open('x/why.pairs'): a,b,k=map(int,l.split()); M[a]=b; M[b]=a
def way(a,b,glue):
	Q=collections.deque([a]); pr={a:None}
	while Q:
		x=Q.popleft()
		if x==b: break
		for m in A[x]:
			if m not in pr: pr[m]=(x,'<'); Q.append(m)
		if glue and x in M and M[x] not in pr and x!=a: pr[M[x]]=(x,'='); Q.append(M[x])
	if b not in pr: return None
	o=[str(b)]; x=b
	while pr[x]: o.append(pr[x][1]); x=pr[x][0]; o.append(str(x))
	return ' '.join(reversed(o))
P=list(map(int,sys.argv[2:]))
for a,b in zip(P[::2],P[1::2]): print(a,b,'by links',way(a,b,False),'| with quads',way(a,b,True),'| back',way(b,a,False),'| back with quads',way(b,a,True),'mates',M.get(a),M.get(b))
