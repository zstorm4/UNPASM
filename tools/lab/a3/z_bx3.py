import sys,itertools
exec(open('py/dome.py').read().split("if __name__")[0])
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
P_='../a2/s145ape/godm_bars.ape';SZ=sizes(P_);S=rd(P_)
m=wm.load('../ret_raw/godm_bars.ape');want=struct.unpack('<4f',m.seg);print(want)
nm,sk,M,V,I=S[0];L=[]
for m_ in M:
	f,n=struct.unpack_from('<2I',m_,1524);two=0;L.append([struct.unpack_from('<3f',V[i],0) for i in I[f:f+n]]);print(m_[8:24].split(b'\0')[0],n,[c for c in m_[1536:1560]])
print(len(S),sum(len(l) for l in L))
for pm in itertools.permutations(range(len(L))):
	s=[0.0]*3
	for k in pm:
		for p in L[k]: s=[g(s[j]+p[j]) for j in range(3)]
	n=sum(len(l) for l in L);print(pm,s,[q/n for q in s],[q*n for q in want[1:]])
