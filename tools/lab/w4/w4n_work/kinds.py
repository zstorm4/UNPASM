import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]
n=0
for k,m in enumerate(s.mats): print(k,m.raw[8:24].split(b'\0')[0].decode(),m.num//3,'fl%x'%m.fl,end=' | ')
print(len(s.ix)//3)
