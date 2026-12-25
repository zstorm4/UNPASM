# mvkind.py <in .wld> <out .wld> <kind> <to end|before kind n>: a source material moved in the file, its triangles with it
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
i,o,k,b=sys.argv[1],sys.argv[2],int(sys.argv[3]),sys.argv[4]; A=open(i,'rb').read(); S=wldsrc.load(i)[0]; M=S.mats; ib=S.voff+188*S.nv; rec=lambda n:A[ib+20*n:ib+20*n+20]
q=[x for x in range(len(M)) if x!=k]; q.insert(len(q) if b=='end' else q.index(int(b)),k); R=[];I=[]
for x in q:
	r=bytearray(M[x].raw); struct.pack_into('<I',r,1524,len(I)); I+=range(M[x].first,M[x].first+M[x].num); R.append(bytes(r))
assert len(I)==len(S.ix); out=A[:M[0].off]+b''.join(R)+A[S.voff:ib]+b''.join(rec(n) for n in I)+A[ib+20*len(S.ix):]; assert len(out)==len(A)
open(o,'wb').write(out); T=wldsrc.load(o)[0]; print([m.raw[8:24].split(b'\0')[0].decode() for m in T.mats][-6:])
