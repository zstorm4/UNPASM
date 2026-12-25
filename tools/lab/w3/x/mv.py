import sys
n=int(sys.argv[1]); o=list(range(n))
for a in sys.argv[3:]:
	if '>' in a: x,y=map(int,a.split('>')); o.remove(x); o.insert(o.index(y)+1,x)
	else: x,y=map(int,a.split(':')); i,j=o.index(x),o.index(y); o[i],o[j]=o[j],o[i]
open(sys.argv[2],'w').write('\n'.join('%d\t0'%z for z in o))
