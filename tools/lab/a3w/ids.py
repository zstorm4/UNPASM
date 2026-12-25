# auto texture layer ids: material kind -> ids by volume (retail / live)
import glob,os,sys,struct,collections;sys.path.insert(0,'.');import wm
for w in sys.argv[1:]:
	for d in('ret','live'):
		K=collections.defaultdict(list)
		for p in sorted(glob.glob('%s/%s_v*.ape'%(d,w))):
			a=open(p,'rb').read();n=a[64];o=wm.U32(a,128);ids=[a[o+24*i] for i in range(n)];m=wm.load(p)
			for i,x in enumerate(m.mats):
				t=wm.U32(a,120)+72*i;q=[ids[z] for z in a[t+24:t+28] if z!=255 and z<n]
				if q: K[(x.shader[2],x.layers,bool(x.lms),tuple(q))].append(int(p[-7:-4]))
		print(w,d,len(K));
		for k,v in sorted(K.items(),key=lambda x:x[0][3]): print('  ',k,v[:14])
