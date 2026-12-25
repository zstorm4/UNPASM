# volsum.py: a volume's average from the pieces, in single floats as pasm sums it
import sys,struct,array; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
TR={2,5,8,16,18,20,21,22,23,29,30,31}
def f32(x,_a=array.array('f',[0])): _a[0]=x; return _a[0]
def load(p,v):
	S=wldsrc.load(p); s=next(q for q in S if q.name=='vol%02d'%v); M=sorted(range(len(s.mats)),key=lambda i:s.mats[i].shader in TR)
	return [(s.mats[i].raw[8:24].split(b'\0')[0].decode(),s.mats[i].shader,[[struct.unpack('<3f',s.pos[j]) for j in s.ix[s.mats[i].first+3*n:s.mats[i].first+3*n+3]] for n in range(s.mats[i].num//3)]) for i in M]
def run(st,T):
	x,y,z,n=st
	for t in T:
		for p in t: x=f32(x+p[0]); y=f32(y+p[1]); z=f32(z+p[2]); n+=1
	return (x,y,z,n)
if __name__=='__main__':
	for v in (1,5):
		st=(0.,0.,0.,0)
		for nm,sh,T in load(sys.argv[1],v): st=run(st,T)
		print(v,st,[repr(c/st[3]) for c in st[:3]])
