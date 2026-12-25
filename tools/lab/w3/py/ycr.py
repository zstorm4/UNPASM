import sys,math,itertools; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
K=load('wl/C1/we09multi09.wld',5); st=(0.,0.,0.,0)
for q in K[:17]: st=run(st,q[2])
T=K[17][2]; U=K[18][2]
def end(T,U):
	s=run(run(st,T),U)
	for q in K[19:]: s=run(s,q[2])
	return s[1]
e0=end(T,U); print('y in',st[1],'end',e0)
s=st
for n,t in enumerate(T):
	s=run(s,[t])
	if n>=40: print('17#%d'%n,[tuple(round(c,2) for c in p) for p in t],s[1])
for n,t in enumerate(U[:16]):
	s=run(s,[t]); print('18#%d'%n,[tuple(round(c,2) for c in p) for p in t],s[1])
# one triangle moved in front / behind the crossing
for n in range(6,156):
	V=[U[n]]+U[:n]+U[n+1:]; d=round((end(T,V)-e0)/.0078125)
	if n<40: print('18: %d first -> %+d'%(n,d),end='; ')
print()
for n in range(48):
	V=T[:n]+T[n+1:]+[T[n]]; d=round((end(V,U)-e0)/.0078125); print('17: %d last -> %+d'%(n,d),end='; ')
