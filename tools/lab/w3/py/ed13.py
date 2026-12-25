p='D:/unpasm-source/Output/meshwork/w3m/py/sibput3.py'; s=open(p).read()
# clones found once, kept in a cache beside the base
s=s.replace("f=bytearray(open(a,'rb').read())","""import pickle,clones
def load_clones():
	c=a+'.clones'
	if os.path.exists(c) and os.path.getmtime(c)>os.path.getmtime(a): return pickle.load(open(c,'rb'))
	unf=[((x[2],x[3]),x[0],x[4]) for x in tris(a)]; unf=[u for u in unf if not find(u[1],u[2])]
	r=clones.find_clones(unf,[(x[0],x[1],x[2],x[3]) for x in SB]); pickle.dump(r,open(c,'wb')); return r
CL,CLS=load_clones(); POS={}
for q_ in os.environ.get('OBJ','').split(';'):
	if q_: POS[int(q_.split(':')[0][1:])]=float(q_.split(':')[1])
def okey(r): return (POS.get(r[2],100000+r[2]) if len(r)>2 else SB[r[0]][1],r[0])		# (an object's place: the sibling's own, a copy's as told, else after all)
f=bytearray(open(a,'rb').read())""",1)
# rank: clones before the moved ones
s=s.replace("		mine=set(pop); free=","		for z in range(len(T)):\n			if rank[z] is None and (mi,z) in CL: c_=CL[(mi,z)]; rank[z]=(c_[1],c_[2],c_[0]); tot['copies']+=1\n		mine=set(pop); free=",1)
s=s.replace("ch.setdefault(SB[r[0]][1],[])","ch.setdefault(okey(r)[0],[])").replace("H=[(rank[h[3]][0],0,0,h[3]) for h in H]","H=[okey(rank[h[3]])+(0,h[3]) for h in H]").replace("chains',{SB[rank[v[0]][0]][1]:","chains',{okey(rank[v[0]])[0]:")
open(p,'w').write(s)
