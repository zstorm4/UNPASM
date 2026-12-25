import sys,itertools
exec(open('py/dome.py').read().split("if __name__")[0])
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
n=sys.argv[1]
m=wm.load('../ret_raw/%s.ape'%n);print('seg',struct.unpack('<4f',m.seg));[print(' mtl',x.layers,struct.unpack('<3f',x.avg)) for x in m.mats]
for P_ in sys.argv[2:]:
	SZ=sizes(P_);S=rd(P_);print(P_)
	for nm,sk,M,V,I in S:
		s=[0.0]*3;tot=0
		for m_ in M:
			f,k=struct.unpack_from('<2I',m_,1524);a=[0.0]*3
			for i in I[f:f+k]:
				p=struct.unpack_from('<3f',V[i],0);s=[g(s[j]+p[j]) for j in range(3)];a=[g(a[j]+p[j]) for j in range(3)]
			tot+=k;iv=g(1.0/k);print('   ',m_[8:24].split(b'\0')[0],k//3,[g(q*iv) for q in a])
		print('  sum/n',[q/tot for q in s])
