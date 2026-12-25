# putord.py <in folder> <world> <kind> <walkjoin -order file> <out folder>: the order put into the whole world
import sys,struct,os,shutil; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,k,o,out=sys.argv[1:6]; s=wldsrc.load(d+'/'+w+'.wld')[0]; f=bytearray(open(d+'/'+w+'.wld','rb').read()); base=s.voff+188*s.nv; t=s.mats[int(k)]
q=[[int(z) for z in l.split()] for l in open(o)]; slots=sorted(z[0] for z in q); ix={z:s.ix[t.first+3*z:t.first+3*z+3] for z in slots}
for z,(i,r) in zip(slots,q):
	v=ix[i]; r=max(r,0); v=v[r:]+v[:r]
	for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*z+c),v[c])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out); print('kind',k,'moved',sum(a!=b[0] for a,b in zip(slots,q)))
