import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc,struct
for i,s in enumerate(wldsrc.load(sys.argv[1])): print(i,s.name,len(s.ix)//3,' '.join('%s'%(t.raw[8:24].split(b'\0')[0].decode()) for k,t in enumerate(s.mats))[:300])
