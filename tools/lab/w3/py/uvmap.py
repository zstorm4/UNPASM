# uvmap.py <folder> <world> <sibling .wld> <kind>...: each group of joined triangles of a kind against each object's material of the sibling, by texture coordinates alone
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from copies import *; from sib import tris
import os; os.chdir('D:/unpasm-source/Output/meshwork/w3m')
def uk(U,sh=(0,0),q=200): return tuple(round((u+sh[0])*q) if k==0 else round((u+sh[1])*q) for p in U for k,u in enumerate(p))
def rots(U): return [U[r:]+U[:r] for r in range(3)]
def load(sibf):
	P=collections.defaultdict(list)
	for i,x in enumerate(tris(sibf)): P[(x[1],x[2],x[0])].append((i,x[5]))
	return P
def fit(U,g,part):
	# (the tile offset by votes)
	V=collections.Counter()
	for z in g[:12]:
		for r in range(3):
			for i,W in part:
				d=(W[0][0]-U[z][r][0],W[0][1]-U[z][r][1])
				if all(abs(W[c][k]-U[z][(r+c)%3][k]-d[k])<.004 for c in range(3) for k in range(2)): V[(round(d[0],2),round(d[1],2))]+=1
	best=(0,None,None)
	for (du,dv),n in V.most_common(4):
		m={}; used=set()
		for z in g:
			b=None
			for i,W in part:
				if i in used: continue
				for r in range(3):
					e=max(abs(W[c][k]-U[z][(r+c)%3][k]-(du,dv)[k]) for c in range(3) for k in range(2))
					if e<.012 and (b is None or e<b[0]): b=(e,i,r)
			if b: m[z]=(b[1],b[2]); used.add(b[1])
		if len(m)>best[0]: best=(len(m),(du,dv),m)
	return best
if __name__=='__main__':
	d,w,sf=sys.argv[1:4]; P=load(sf)
	import wldsrc as ws
	M=ws.load(d+'/'+w+'.wld')[0].mats
	for k in map(int,sys.argv[4:]):
		tex=M[k].raw[8:24].split(b'\0')[0].lower().decode(); T,U,G=groups(d+'/'+w+'.wld',k)
		for g in G:
			R=[]
			for key,part in P.items():
				if key[2]!=tex or len(part)>4*len(g) or len(part)<len(g)*.5: continue
				b=fit(U,g,part); R.append((b[0],key,len(part),b[1]))
			R.sort(key=lambda r:(-r[0],r[2])); print(k,tex,len(g),R[:3],flush=True)
