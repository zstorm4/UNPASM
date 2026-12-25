# mergek.py <in .wld> <out .wld> <kind a> <kind b>: a's triangles put before b's in b, and kind a taken out (one source material the finder made two of)
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
i,o,a,b=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); A=open(i,'rb').read(); S=wldsrc.load(i)[0]; assert a<b; M=S.mats; ib=S.voff+188*S.nv
rec=lambda n:A[ib+20*n:ib+20*n+20]; ma,mb=M[a],M[b]; assert ma.first+ma.num<=mb.first
order=list(range(0,ma.first))+list(range(ma.first+ma.num,mb.first))+list(range(ma.first,ma.first+ma.num))+list(range(mb.first,len(S.ix)))
R=[]
for k,m in enumerate(M):
	if k==a: continue
	r=bytearray(m.raw)
	if a<k<b: struct.pack_into('<I',r,1524,m.first-ma.num)
	if k==b: struct.pack_into('<II',r,1524,m.first-ma.num,m.num+ma.num)
	R.append(bytes(r))
h=bytearray(A[:M[0].off]); p=M[0].off-48+20; assert struct.unpack_from('<I',h,p)[0]==len(M); struct.pack_into('<I',h,p,len(M)-1)
q=bytes(h[:132]).find(struct.pack('<I',len(A))); assert q>=0; struct.pack_into('<I',h,q,len(A)-1692); out=bytes(h)+b''.join(R)+A[S.voff:ib]+b''.join(rec(n) for n in order)+A[ib+20*len(S.ix):]
open(o,'wb').write(out); T=wldsrc.load(o)[0]; print(len(M),'->',len(T.mats),'kind',b-1,T.mats[b-1].num//3)
