exec(open('z_sky.py').read().split("t,w=T(2)")[0])
import random
t,w=T(0);P=collections.Counter(p for q in t for p in q);pole=max(P,key=P.get);R,rest=rings(t,pole);n=22
at={pole:(-1,0)}
for i,r_ in enumerate(R):
	for k,p in enumerate(r_): at[p]=(i,k)
info={}
for q in t:
	a=[at[p] for p in q];ring=max(x[0] for x in a);ou=[x for x in a if x[0]==ring];inn=[x for x in a if x[0]==ring-1]
	# column: that of the side's lower one
	side=ou if len(ou)==2 else inn;c=sorted(x[1] for x in side);col=c[0] if c[1]-c[0]==1 else c[1]
	info[q]=(ring,len(ou),col)
def y(L):
	s=0.0
	for q in L:
		for p in q: s=g(s+p[1])
	return g(s*g(1.0/(3*len(L))))
print('want',w[1])
def show(nm,L): print(nm,y(L),av(L))
tt=list(t)
for up in(1,-1):
	for cd in(1,-1):
		for od in(1,-1):
			show('rows %d %d %d'%(up,cd,od),sorted(tt,key=lambda q:(up*info[q][0],cd*info[q][2],od*info[q][1])))
			show('cols %d %d %d'%(up,cd,od),sorted(tt,key=lambda q:(cd*info[q][2],up*info[q][0],od*info[q][1])))
			show('rows strips %d %d %d'%(up,cd,od),sorted(tt,key=lambda q:(up*info[q][0],od*info[q][1],cd*info[q][2])))
random.seed(1)
for i in range(3): random.shuffle(tt);show('random',tt)
