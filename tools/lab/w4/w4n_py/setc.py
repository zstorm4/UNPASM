# setc.py <in> <out> <kinds> <x,y,z>=<n3|->;<uv2|->;<rgb3|-> ...: a corner's normal, uv (all layers alike), colour set in these kinds
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
i,o,ks=sys.argv[1:4]; ks={int(k) for k in ks.split(',')}; s=wldsrc.load(i)[0]; f=bytearray(open(i,'rb').read()); n=0
V={j for k in ks for j in s.ix[s.mats[k].first:s.mats[k].first+s.mats[k].num]}; other={j for k,m in enumerate(s.mats) if k not in ks for j in s.ix[m.first:m.first+m.num]}
assert not V&other or 1
for a in sys.argv[4:]:
	p,v=a.split('='); p=[float(z) for z in p.split(',')]; nm,uv,c=v.split(';')
	for j in V:
		if math.dist(struct.unpack('<3f',s.pos[j]),p)<.003:
			b=s.voff+188*j; n+=1
			if j in other: print('shared with other kinds',j)
			if nm!='-': struct.pack_into('<3f',f,b+12,*[float(z) for z in nm.split(',')])
			if uv!='-':
				u=[float(z) for z in uv.split(',')]
				for l in range(2): struct.pack_into('<2f',f,b+40+8*l,*u)
			if c!='-': struct.pack_into('<3f',f,b+24,*[float(z) for z in c.split(',')])
open(o,'wb').write(f); print(n,'corners set')
