# put.py: the joint order written into each rock's file (rkj)
import os,sys,struct
os.environ['CIN']='rk8'; os.environ['COUT']='rk_tmp'
exec(open('z_cons.py').read().split("os.makedirs(OUT")[0])
best=[int(x) for x in open('joint/best.txt').read().split()[1:]]; os.makedirs('rkj',exist_ok=True)
for n in N:
	fc=[int(l.split()[14]) for l in open('joint/%s.txt'%n[-1]).read().split('\n')[1:] if l]
	at={g:(i,r) for i,(g,r) in enumerate(O[n])}; new=[]
	for g in best:
		i,r=at[g]; t=L[n][1][i]; k=(fc[g]-r)%3; new+=[t[k],t[(k+1)%3],t[(k+2)%3]]
	raw=bytearray(open('rk8/%s.ape'%n,'rb').read()); p=len(raw)-20*len(new)
	for q,v in enumerate(new): raw[p+q*20:p+q*20+4]=struct.pack('<I',v)
	open('rkj/%s.ape'%n,'wb').write(raw)
