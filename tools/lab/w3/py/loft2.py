import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from uvmap import *
P=load('D:/unpasm-source/Original_Sources/worlds/werrreactr1.wld')
def cl(xs,e=.006):
	xs=sorted(xs); o=[xs[0]]
	for x in xs:
		if x-o[-1]>e: o.append(x)
	return o
def show(tag,L,n):
	us=cl([u for _,W in L for u,v in W]); vs=cl([v for _,W in L for u,v in W]); ix=lambda s,x:min(range(len(s)),key=lambda i:abs(s[i]-x))
	print(tag,len(L),'u',len(us),us[:4],'v',len(vs),vs[:4]); print('  '+' '.join('/'.join('%d.%d'%(ix(us,u),ix(vs,v)) for u,v in W) for _,W in L[:n]))
show('47',P[(47,0,'terr_bub01')],14); show('48',P[(48,0,'terr_bub01')],14)
for k in (29,38):
	T,U,G=groups(sys.argv[1]+'/we09multi09.wld',k)
	for g in G[:4]: show('kind %d'%k,[(z,U[z]) for z in sorted(g)],14)
