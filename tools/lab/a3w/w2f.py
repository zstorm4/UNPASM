# per world: verts of non-bump materials with zero / default / real basis (bump known by the material having any... here: just the totals)
import sys;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work')
import wm,struct,collections,os,glob
nm={(0.,0.,1.,1.,0.,0.):'default',(0.,)*6:'zero'}
W=collections.defaultdict(collections.Counter)
for d in sys.argv[1:]:
	for p in sorted(glob.glob(d+'/*.ape')):
		a=open(p,'rb').read();mis=struct.unpack_from('<I',a,132)[0];n=struct.unpack_from('<I',a,mis+28)[0]
		for i in range(a[mis+2]):
			c,=struct.unpack_from('<I',a,n+48*i+8);b,=struct.unpack_from('<I',a,n+48*i+20)
			if b:
				for q in struct.iter_unpack('<6f',a[b:b+24*c]): W[os.path.basename(p)[:-9],d][nm.get(q,'real')]+=1
for k in sorted(W): print(*k,dict(W[k]))
