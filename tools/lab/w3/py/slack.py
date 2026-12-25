# slack.py <links> <n items> <item>...: earliest and latest place the links allow each item, and which items (count) stand between
import sys; f=sys.argv[1]; N=int(sys.argv[2]); A=[0]*N; B=[0]*N
for l in open(f):
	a,b=map(int,l.split()); A[a]|=1<<b; B[b]|=1<<a
# closure (ours is an order that keeps all links: go through it)
for i in range(N):
	m=B[i]; r=m
	while m: j=m.bit_length()-1; r|=B[j]; m&=~(1<<j); m&=~B[j]
	B[i]=r
for i in range(N-1,-1,-1):
	m=A[i]; r=m
	while m: j=(m&-m).bit_length()-1; r|=A[j]; m&=~(1<<j); m&=~A[j]
	A[i]=r
if sys.argv[3]=='all':
	o=[(i,bin(B[i]).count('1'),N-1-bin(A[i]).count('1')) for i in range(N)]; w=[(q[0],q[1],q[2]) for q in o if q[2]-q[1]>int(sys.argv[4])]; print(len(w)); print(' '.join('%d:%d-%d'%q for q in w))
else:
	for i in map(int,sys.argv[3:]): print(i,bin(B[i]).count('1'),N-1-bin(A[i]).count('1'))
