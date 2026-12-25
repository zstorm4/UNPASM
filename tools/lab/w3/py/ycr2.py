import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
K=load('wl/C1/we09multi09.wld',5); st=(0.,0.,0.,0)
for q in K[:17]: st=run(st,q[2])
def end(T,U):
	s=run(run(st,T),U)
	for q in K[19:]: s=run(s,q[2])
	return s
T=K[17][2]; U=K[18][2]; e=end(T,U); d=lambda s:tuple(round((s[c]-e[c])/u) for c,u in enumerate((.125,.0078125,.125)))
print('swaps 18');
for a in range(0,9):
	for b in range(a+1,30):
		V=list(U); V[a],V[b]=V[b],V[a]; r=d(end(T,V))
		if any(r): print((a,b),r,end=' ')
print('\nrotations 18')
for a in range(0,10):
	for r in (1,2): V=list(U); V[a]=V[a][r:]+V[a][:r]; print((a,r),d(end(T,V)),end=' ')
print('\nmoves 18')
for a in range(0,24):
	for b in range(0,10):
		if a!=b: V=list(U); x=V.pop(a); V.insert(b,x); r=d(end(T,V)); any(r) and print((a,'to',b),r,end=' ')
print('\nrotations and swaps 17')
for a in range(38,48):
	for r in (1,2): V=list(T); V[a]=V[a][r:]+V[a][:r]; q=d(end(V,U)); any(q) and print((a,r),q,end=' ')
	for b in range(38,48): V=list(T); V[a],V[b]=V[b],V[a]; q=d(end(V,U)); any(q) and print((a,'<>',b),q,end=' ')
print()
# the entry a little different
for k in range(-6,7):
	s=(st[0],st[1]+k*.0078125,st[2],0); s=run(run(s,T),U)
	for q in K[19:]: s=run(s,q[2])
	print(k,round((s[1]-e[1])/.0078125),end='; ')
