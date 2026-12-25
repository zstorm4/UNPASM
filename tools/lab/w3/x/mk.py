import sys
k,n,out=int(sys.argv[1]),int(sys.argv[2]),sys.argv[3]; o=list(range(n)); t=[0]*n
for a in sys.argv[4:]:
	x,y=a.split(':')
	if x[0]=='t': t[int(x[1:])]=int(y)
	else: x,y=int(x),int(y); o[x],o[y]=o[y],o[x]
open(out,'w').write('\n'.join('%d\t%d'%(z,t[z]) for z in o))
