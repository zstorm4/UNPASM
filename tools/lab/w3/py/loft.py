import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from uvmap import *
P=load('D:/unpasm-source/Original_Sources/worlds/werrreactr1.wld')
def show(tag,L,n):
	us=sorted({round(u,2) for _,W in L for u,v in W}); vs=sorted({round(v,2) for _,W in L for u,v in W}); print(tag,len(L),'u',us,'v',vs)
	print('  '+' '.join('%s'%('/'.join('%d.%d'%(us.index(round(u,2)),vs.index(round(v,2))) for u,v in W)) for _,W in L[:n]))
show('43 met',P[(43,0,'terr_met09')],16); show('43 strip',P[(43,1,'terr_strip1')],16)
T,U,G=groups('I5/we09multi09.wld',24)
for g in G:
	if len(g)==96: show('L met',[(z,U[z]) for z in g],16)
T,U,G=groups('I5/we09multi09.wld',27)
for g in G:
	if len(g) in(192,120): show('strip %d'%len(g),[(z,U[z]) for z in g],16)
