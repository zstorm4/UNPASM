# broke.py <order file> <pairs file>: the quads an order takes apart
import sys
p={int(l.split()[0]):i for i,l in enumerate(open(sys.argv[1]))}; b=[]
for l in open(sys.argv[2]):
	a,c,k=map(int,l.split())
	if abs(p[a]-p[c])!=1: b.append((a,c,k,p[c]-p[a]))
	elif p[c]<p[a]: b.append((a,c,k,'turned'))
print(len(b),b[:30])
