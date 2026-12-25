import sys
n=int(sys.argv[1]); o=list(range(n))
for a in sys.argv[3:]: x,y=map(int,a.split('<')); o.remove(x); o.insert(o.index(y),x)
open(sys.argv[2],'w').write('\n'.join('%d\t0'%z for z in o))
