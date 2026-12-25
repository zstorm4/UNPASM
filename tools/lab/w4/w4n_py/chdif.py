# chdif.py <folder> <world> <csv of lmpack -out> <vol>: charts whose triangles are not together, or not alike, in retail (by each triangle's own shift from ours to retail's), with the triangles about them
import sys,csv,collections,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,f,v=sys.argv[1:5]; P=wldsrc.load('wl/'+d+'/'+w+'.wld'); C=collections.OrderedDict(); T={}
for q in csv.reader(open(f).read().splitlines()[1:]):
	if q[0]!=v: continue
	k=(int(q[1]),int(q[2]),int(q[3]),q[4]!='0'); u=[float(x) if x else -1 for x in q[6:18]]; C.setdefault(int(q[5]),[]).append(k); T[k]=u
def pos(k): s=P[k[0]]; m=s.mats[k[1]]; return ' '.join('(%.2f,%.2f,%.2f)'%struct.unpack('<3f',s.pos[i]) for i in s.ix[m.first+3*k[2]:m.first+3*k[2]+3])
R=collections.defaultdict(list)
# retail's charts: triangles that share two corners' texels
E=collections.defaultdict(list); par={k:k for k in T}
def fd(a):
	while par[a]!=a: a=par[a]
	return a
for k,u in T.items():
	c=[(round(u[6+2*i],2),round(u[7+2*i],2)) for i in range(3)]
	for i in range(3): E[c[i]].append(k)
for x in E.values():
	for a in x[1:]: par[fd(a)]=fd(x[0])
for k in T: R[fd(k)].append(k)
OC={k:c for c,ks in C.items() for k in ks}; n=0
for r,ks in sorted(R.items(),key=lambda x:min(OC[k] for k in x[1])):
	cs=collections.Counter(OC[k] for k in ks); same=len(cs)==1 and len(C[list(cs)[0]])==len(ks)
	if same: continue
	n+=1; print('retail chart of',len(ks),'ours',dict(cs),{c:len(C[c]) for c in cs}); 
	for k in sorted(ks)[:int(sys.argv[5]) if len(sys.argv)>5 else 6]: print('    %d.%d #%d%s chart %d'%(k[0],k[1],k[2],'B' if k[3] else '',OC[k]),pos(k))
print(n,'charts not alike')
