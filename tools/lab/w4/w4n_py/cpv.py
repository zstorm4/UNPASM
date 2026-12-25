# cpv.py <in .wld> <out .wld> <from>:<to>...: whole vertices copied over others (a corner the solving back had short of the true one)
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,o=sys.argv[1:3]; s=wldsrc.load(a)[0]; f=bytearray(open(a,'rb').read())
for q in sys.argv[3:]:
	x,y=map(int,q.split(':')); X=f[s.voff+188*x:s.voff+188*(x+1)]; Y=f[s.voff+188*y:s.voff+188*(y+1)]; print(q,'bytes changed at',[i for i in range(188) if X[i]!=Y[i]]); f[s.voff+188*y:s.voff+188*(y+1)]=X
open(o,'wb').write(f)
