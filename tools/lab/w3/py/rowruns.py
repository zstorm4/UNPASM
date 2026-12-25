# rowruns.py <folder now> <folder the rows are numbered in (J8)> <kind> <rows file>: the kind's order as runs of the rows (r<row>:<first>-<last place>), the rest as '-'
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
def tri(p,k):
	S=wldsrc.load(p+'/we09multi09.wld')[0]; t=S.mats[k]; o=[]
	for q in range(t.first,t.first+t.num,3): v=[S.pos[i]+S.uv[i] for i in S.ix[q:q+3]]; r=min(range(3),key=lambda r:v[r:]+v[:r]); o.append(tuple(v[r:]+v[:r]))
	return o
if __name__=='__main__':
	a,b,k,f=sys.argv[1:5]; k=int(k); A=tri(a,k); B=tri(b,k); num={}
	for i,x in enumerate(B): num.setdefault(x,[]).append(i)
	it=[num[x].pop(0) for x in A]; R=[[int(z) for z in l.split()] for l in open(f) if l.strip()]; w={z:(n,j) for n,l in enumerate(R) for j,z in enumerate(l)}
	print([len(r) for r in R]); out=[]; 
	for z in it:
		r=w.get(z,(-1,0)); 
		if out and out[-1][0]==r[0] : out[-1][2]=r[1]; out[-1][3]+=1
		else: out.append([r[0],r[1],r[1],1])
	print(len(out),'runs'); print(' '.join('%s%d'%('-' if q[0]<0 else 'r%d:%d-%dx'%(q[0],q[1],q[2]),q[3]) for q in out))
