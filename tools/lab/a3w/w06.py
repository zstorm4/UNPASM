a=open('rec/fix/we06multi06.wld','rb').read();b=open('rec/dep/we06multi06.wld','rb').read()
d=[i for i in range(len(a)) if a[i]!=b[i]];g=[]
for i in d:
	if g and i-g[-1][1]<8: g[-1][1]=i
	else: g.append([i,i])
import struct
for s,e in g: print(s,e-s+1,a[s-2:e+3].hex(),b[s-2:e+3].hex())
