# label.py <whole .wld> <siblings> <out>: every whole triangle's object, number in it, and corners from its first one (kind TAB texture TAB triangle TAB object TAB number TAB nine places)
import sys,os,runpy
b,s,out=sys.argv[1:4]; sys.argv=['x',b,s,'-','-','NUL','60']; os.environ['KINDS']=''
g=runpy.run_path('D:/unpasm-source/Output/meshwork/w4n/py/sibput3.py'); SB,find,CL,half,MOVED,inpl=(g[k] for k in('SB','find','CL','half','MOVED','inpl')); T=list(g['tris'](b)); lab=[None]*len(T)
used=set(); by={}
for n,x in enumerate(T): by.setdefault(x[0],[]).append(n)
for n,x in enumerate(T):
	f=[q for q in find(x[0],x[4]) if q[0] not in used] or find(x[0],x[4])
	if f: used.add(f[0][0]); lab[n]=('%d'%SB[f[0][0]][1],f[0][0],f[0][1]); continue
	c=CL.get((x[2],x[3]))
	if c: lab[n]=(('%d'%SB[c[1]][1]) if c[0] in MOVED else 'c%d'%c[0],c[1],c[2]); used.add(c[1]) if c[0] in MOVED else 0
for tex,L in by.items():
	free={i for i,x in enumerate(SB) if x[0]==tex and i not in used}
	if not free: continue
	for n in L:
		if lab[n] is None:
			h=half(tex,T[n][4],T[n][5],free)
			if h: lab[n]=('%d'%SB[h[0][0]][1],h[0][0],h[0][1]); free.discard(h[0][0])
# what is left: pieces that hang together, over all kinds
par={}
def f(x):
	while par.setdefault(x,x)!=x: par[x]=par[par[x]]; x=par[x]
	return x
rd=lambda p:tuple(round(c,2) for c in p)
for n,x in enumerate(T):
	if lab[n] is None:
		for p in x[4]: par[f(rd(p))]=f(rd(x[4][0]))
no={}
for n,x in enumerate(T):
	if lab[n] is None: lab[n]=('n%d'%no.setdefault(f(rd(x[4][0])),len(no)),n,0)
with open(out,'w') as o:
	for n,x in enumerate(T):
		a,i,r=lab[n]; c=(3-r)%3; P=x[4][c:]+x[4][:c]; o.write('%d\t%s\t%d\t%s\t%d\t%s\n'%(x[2],x[0],x[3],a,i,' '.join('%.9g'%v for p in P for v in p)))
import collections; C=collections.Counter(l[0][0] if l[0][0] in 'cn' else 'sib' for l in lab); print(len(T),dict(C),'objects',len({l[0] for l in lab}))
