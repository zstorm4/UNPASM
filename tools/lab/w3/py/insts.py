# insts.py <in folder> <world> <sibling .wld> <out folder> <kind>...: a kind's groups as instances of the sibling's objects, wherever they were set and however turned (texture coordinates, then places): one block an instance,
# in the sibling's order and from its corners; what is not found keeps its place as a block of its own
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from copies import *; from sib import tris; import os,shutil
os.chdir('D:/unpasm-source/Output/meshwork/w3m'); d,w,sf,out=sys.argv[1:5]; P=collections.defaultdict(list); f=bytearray(open(d+'/'+w+'.wld','rb').read()); S=wldsrc.load(d+'/'+w+'.wld')[0]
for i,x in enumerate(tris(sf)): P[(x[1],x[2],x[0])].append((i,x[4],x[5]))
INST={}
for k in map(int,sys.argv[5:]):
	t=S.mats[k]; tex=t.raw[8:24].split(b'\0')[0].lower().decode(); T,U,G=groups(d+'/'+w+'.wld',k); parts=[(key,v) for key,v in P.items() if key[2]==tex]; B=[]; un=0; turned=0; J={}
	uq={}
	for key,v in parts:
		E=collections.defaultdict(list)
		for j,(i,Q,W) in enumerate(v): 
			for r in range(3): E[tuple(round(c*20) for p in W[r:]+W[:r] for c in p)].append((j,r))
		uq[key]=E
	for g in G:
		left=list(g)
		while left:
			best=(0,)
			# (known instances first: another group of an object already placed)
			for key,v in parts:
				E=uq[key]; tried=set()
				for z in left[:4]:
					for y in list(E.get(tuple(round(c*20) for p in U[z] for c in p),()))[:4]:
						j,r=y; Q=v[j][1]; W=v[j][2]; Q=Q[r:]+Q[:r]; W=W[r:]+W[:r]
						if max(abs(a-b) for p,q in zip(U[z],W) for a,b in zip(p,q))>.01: continue
						if max(abs(math.dist(T[z][c],T[z][(c+1)%3])-math.dist(Q[c],Q[(c+1)%3])) for c in range(3))>.1: continue
						M,mv=clones.turn(Q,T[z]); C=collections.defaultdict(list)
						for b in left: C[tuple(math.floor(c/2) for c in [sum(p[e] for p in T[b])/3 for e in range(3)])].append(b)
						m={}
						for i,q,u in v:
							A=[clones.app(M,mv,p) for p in q]; ce=[sum(p[e] for p in A)/3 for e in range(3)]
							for bx in itertools.product(*[{math.floor((c-.2)/2),math.floor((c+.2)/2)} for c in ce]):
								for b in C.get(bx,()):
									if b in m: continue
									for r2 in range(3):
										if all(math.dist(A[c],T[b][(c+r2)%3])<.15 for c in range(3)): m[b]=(i,r2)
						if len(m)>best[0]: best=(len(m),key,m,tuple(round(x,1) for r_ in M for x in r_)+tuple(round(x) for x in mv))
			if best[0]>=max(3,.3*len(left)) or best[0]>=6:
				J.setdefault((best[1][0],)+best[3],[]).append((best[1],best[2])); left=[z for z in left if z not in best[2]]
			else: J[('-',left[0])]=[(None,{z:(z,0) for z in left})]; un+=len(left); left=[]
	# (instances whose moves differ by rounding are one)
	L=[]
	for key,gs in J.items():
		for q in L:
			if key[0]!='-' and q[0][0]==key[0] and all(abs(a-b)<=(.11 if n<9 else 1.1) for n,(a,b) in enumerate(zip(q[0][1:],key[1:]))): q[1].extend(gs); break
		else: L.append([key,list(gs)])
	B=[]
	for key,gs in L: m={z:v for _,x in gs for z,v in x.items()}; o=sorted(m,key=lambda z:m[z][0]); B.append((sum(o)/len(o),key,o,m))
	B.sort(key=lambda b:b[0]); print('kind',k,tex,len(T),'instances',[(b[1][0],len(b[2])) for b in B],'not found',un,'begun elsewhere',sum(1 for b in B for z in b[2] if b[3][z][1]))
	new=[(z,b[3][z][1]) for b in B for z in b[2]]; base=S.voff+188*S.nv
	for n,(z,r) in enumerate(new):
		ix=S.ix[t.first+3*z:t.first+3*z+3]; ix=ix[r:]+ix[:r]
		for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*n+c),ix[c])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out)
