import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
TR={2,5,8,16,18,20,21,22,23,29,30,31}
S=wldsrc.load(sys.argv[1]); s=max(S,key=lambda q:len(q.mats)) ; L=[]
g=lambda t:struct.unpack_from('<i',t.raw,1532+16)[0]
print([struct.unpack_from('<8i',t.raw,1532) for t in s.mats][:2])
for k,t in enumerate(s.mats):
	o=struct.unpack_from('<%s'%'i',t.raw,1532+int(sys.argv[2]))[0]; T=t.shader in TR
	i=next((i for i,(q,oo,TT) in enumerate(L) if ((TT and o>oo) if T else (TT or o>oo))),len(L)); L.insert(i,(k,o,T))
print([(k,o,'T' if T else '') for k,o,T in L if o or T]); print('order',[k for k,o,T in L])
