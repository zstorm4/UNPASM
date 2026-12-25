# splitk.py <in df> <out df> <kind> <first item of the second part>: the kind as two alike, one after the other
import sys,re
i,o,k,c=sys.argv[1:5]; c=int(c); L=open(i,newline='').read().split('\n'); kl=[n for n,l in enumerate(L) if l.startswith('#! walk kind')][int(k)]; ki=kl+1; cr='\r' if L[ki].endswith('\r') else ''; it=[]
for q in L[ki].rstrip('\r').split(' ')[3:]:
	m=re.match(r'(.*\.)(\d+)([a-z]?)\+(\d+)$',q); it+=['%s%d%s'%(m[1],int(m[2])+z,m[3]) for z in range(int(m[4]))] if m else [q]
L[ki:ki+1]=['#! walk tris '+' '.join(it[:c])+cr,L[kl],'#! walk tris '+' '.join(it[c:])+cr]; open(o,'w',newline='').write('\n'.join(L)); print(len(it))
