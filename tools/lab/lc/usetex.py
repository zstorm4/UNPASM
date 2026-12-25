# usetex.py : every texture on a see-through shader in a bake, by world: the world's own materials and its static, used objects' -> usetex.tsv (texture, worlds, objects' meshes). * = a world whose lighting the cloud fitter holds
import sys,os,glob,struct,collections; import geocmp as G, objlist as OL; U=struct.unpack_from; SH={1,2,5,7,8,10,12,16,29,30}
src={os.path.basename(p)[:-4].lower():p for p in glob.glob('mp/*.wld')}
M='D:/unpasm-source/Output/meshwork/LC/sc/live/all'
for w in open('camp.txt').read().split(): src[w]=w+'/ctl/'+w+'.wld' if os.path.exists(w+'/ctl/'+w+'.wld') else None
T=collections.defaultdict(set); C={}
def objtags(k):
	if k not in C: C[k]={t for v,t in OL.mesh(OL.APE+k+'.ape') if t} if os.path.exists(OL.APE+k+'.ape') else set()
	return C[k]
miss=[]
for w,p in sorted(src.items()):
	if not p: miss.append(w); continue
	o,t=G.rd(p)
	for x in t:
		fl=x[1]|x[2]; sh=U('<i',x[5],8)[0]
		if sh in SH and not fl&0x41 and not (fl&0x20 and not fl&0x80): T[x[0]].add(w)
	for x in o:
		if x[1]&1 and not x[1]&0x18000:
			for g in objtags(x[0]): T[g].add(w)
cl={'we04multi04','we05multi05','we07multi07','we08multi08','we14multi14'}
with open('usetex.tsv','w') as f:
	for k in sorted(T): f.write(k+'\t'+' '.join(sorted((w[:4] if 'multi' in w else w)+('*' if w in cl else '') for w in T[k]))+'\n')
print('textures',len(T),'worlds',len([1 for p in src.values() if p]),'campaign not prepared yet',miss)
for k in sys.argv[1:]: print(k,'|',' '.join(sorted((w[:4] if 'multi' in w else w)+('*' if w in cl else '') for w in T.get(k,[]))))
