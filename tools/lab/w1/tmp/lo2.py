import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w1/py'); import lmobj,re,collections,glob,struct
d='D:/unpasm-source/Output/meshwork/w2g/srcG'; G=lmobj.G
def names(p,w): a=open(p,'rb').read(); return [int(m.group(0)[:3]) for m in re.finditer(rb'\d{3}'+w[3:].encode(),a[len(a)//2:])]
for w in sys.argv[1:]:
	O=lmobj.objs(d+'/%s.wld'%w); F=[struct.unpack_from('<I',b,16)[0] for n,b in O]; nv=len(glob.glob(G+'wld/vol_ret/%s_v*.ape'%w)); S=lmobj.order([(i,O[i][0]) for i in range(len(O)) if F[i]&1 and not F[i]&0x8000])
	print(w,'ours baked',sorted(z for z in names(G+'w2g/sc/base/all/%s.wld'%w,w) if z>=nv)); print('  retail',sorted(z for z in names(G+'w1/tmp/rr/%s.wld'%w,w) if z>=nv)); r=[]
	for k,i in enumerate(S):
		n=O[i][0]+('*' if F[i]&0x200 else '')
		if r and r[-1][0]==n: r[-1][1]+=1
		else: r.append([n,1,nv+k])
	print('  sim',' '.join('%s x%d@%d'%tuple(x) for x in r)); print('  no lm use',collections.Counter(O[i][0] for i in range(len(O)) if F[i]&0x8000))
