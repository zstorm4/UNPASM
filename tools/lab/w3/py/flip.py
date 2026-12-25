# flip.py <in> <world> <out> <kind>[:items]...: a two-sided kind's triangles modelled the other way round (its backs the art's fronts: corners 1 0 2), normals turned with them
import sys,os,shutil,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,out=sys.argv[1:4]; s=wldsrc.load(d+'/'+w+'.wld')[0]; f=bytearray(open(d+'/'+w+'.wld','rb').read()); base=s.voff+188*s.nv
for a in sys.argv[4:]:
	k,_,it=a.partition(':'); t=s.mats[int(k)]; Z=[int(z) for z in it.split(',')] if it else range(t.num//3); V=set()
	for z in Z:
		ix=s.ix[t.first+3*z:t.first+3*z+3]; V|=set(ix); ix=[ix[1],ix[0],ix[2]]
		for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*z+c),ix[c])
	for i in V:
		n=struct.unpack_from('<3f',f,s.voff+188*i+12); struct.pack_into('<3f',f,s.voff+188*i+12,*[-x if x else x for x in n])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out)
