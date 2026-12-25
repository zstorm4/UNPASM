# segavg.py <wl folder> <world>: each volume's average over its corners (backs left out), in pasm's floats and the file's order, against retail's (from lmjoint -seg, build b7)
import sys,struct,re,subprocess; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
f,w=sys.argv[1:3]; t=subprocess.run(['D:/unpasm-source/Output/meshwork/w4n/b7/lmtools.exe','lmjoint','D:/unpasm-source/Original_Sources/retailxbox.mst',f,w,'-seg'],capture_output=True,text=True).stdout
W={int(m[1]):[float(x) for x in m.groups()[4:7]] for m in re.finditer(r'mesh (\d+) \((\S+) (\S+) (\S+) for (\S+) (\S+) (\S+)\)',t)}
for v,s in enumerate(z for z in wldsrc.load(f+'/'+w+'.wld') if z.name.startswith('vol')):


	if v not in W: print(s.name,'right already'); continue
	x=[0,0,0]; n=0
	for m in s.mats:
		for i in s.ix[m.first:m.first+m.num]:
			p=struct.unpack('<3f',s.pos[i]); n+=1
			for a in range(3): x[a]+=p[a]
	print(s.name,'mesh',v,'off by',['%.5f'%(x[a]/n-W[v][a]) for a in range(3)])
