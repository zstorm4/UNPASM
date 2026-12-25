# ord.py <whole .wld> <sib spec> <out .wld> [opt=val]... : each kind in blocks (an object of the sibling, or a copy of one), each in the sibling's order with its corners; the rest by un=p|e|s (after what stands before it, end, start)
# blk=14,c9.14,...: the blocks in this order (others by where their middle stands); u=0: matches by texture coordinates alone not used; k=0.5,0.7: these kinds only; per kind: 0.13.un=e, 0.13.blk=...
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from cand import *
import pickle
def cached(w,b):
	import hashlib; h=W+'x/m_%s.pkl'%hashlib.md5(open(w,'rb').read()+b.encode()).hexdigest()[:10]
	if os.path.exists(h): return pickle.load(open(h,'rb'))
	r=match(w,b)[:2]; pickle.dump(r,open(h,'wb')); return r
def nm(g): return ('%d'%g[4]) if g[0]==0 else 'c%d.%d'%(g[0]-1,g[4])
PART={}
def parts(b):
	# (each triangle of the sibling: which material of its object it is of; a part attached later stands after the object's own, material by material)
	i=0
	for bb in b.split('+'):
		for x in tris(bb.split('@')[0]): PART[i]=x[2]; i+=1
def order(kn,ns,got,o):
	op=lambda k,d: o.get(kn+'.'+k,o.get(k,d)); G={n:got[n] for n in ns if n in got and (got[n][3]!='u' or op('u','1')=='1') and nm(got[n]) not in op('drop','').split(',')}
	bl=collections.defaultdict(list); pos={n:z for z,n in enumerate(ns)}
	for n in G: bl[nm(G[n])].append(n)
	# (blocks of one or two are strays: a part of the largest block round them)
	ex=[x for x in op('blk','').split(',') if x]
	mid={b:sorted(pos[n] for n in v)[len(v)//2] for b,v in bl.items()}; so=sorted(bl,key=lambda b:(0,ex.index(b)) if b in ex else (1,mid[b]))
	if op('part','')=='1' and PART:
		first={}; 
		for z,b in enumerate(so): first.setdefault(int(b.split('.')[-1]),z)
		new=sorted(G,key=lambda n:(first[G[n][4]],PART[G[n][1]],so.index(nm(G[n])),G[n][1]))
	else: new=[n for b in so for n in sorted(bl[b],key=lambda n:G[n][1])]
	un=[n for n in ns if n not in G]; m=op('un','p')
	if m=='e': new+=un
	elif m=='s': new=un+new
	else:
		after=collections.defaultdict(list); last=None
		for n in ns:
			if n in G: last=n
			else: after[last].append(n)
		new=after[None]+[y for n in new for y in [n]+after[n]]
	return new,G,so
def write(wld,A,got,o,out):
	f=bytearray(open(wld,'rb').read()); segs=wldsrc.load(wld); kinds=collections.defaultdict(list); ks=[k for k in o.get('k','').split(',') if k]
	for n,x in enumerate(A): kinds[(x[1],x[2])].append(n)
	info={}
	for (si,mi),ns in kinds.items():
		kn='%d.%d'%(si,mi)
		if ks and kn not in ks: continue
		s=segs[si]; t=s.mats[mi]; base=s.voff+188*s.nv; new,G,so=order(kn,ns,got,o); info[kn]=(new,G,so)
		for z,n in enumerate(new):
			q=t.first+3*A[n][3]; ix=s.ix[q:q+3]; r=(3-G[n][2])%3 if n in G else 0; ix=ix[r:]+ix[:r]
			for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*z+c),ix[c])
	open(out,'wb').write(f); return info
if __name__=='__main__':
	wld,b,out=sys.argv[1:4]; o=dict(x.split('=',1) for x in sys.argv[4:]); A,got=cached(wld,b); parts(b); i=write(wld,A,got,o,out)
	if 'v' in o:
		for k,(new,G,so) in i.items(): print(k,len(new),'found',len(G),so)
