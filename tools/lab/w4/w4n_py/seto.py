# seto.py <in df> <out df> <kind number> <order as undsolve.py prints it, a file>: the kind's items in that order
import sys,re
i,o,k,f=sys.argv[1:5]; O=eval(re.search(r'\[[0-9, ]+\]',[l for l in open(f) if l.startswith('True')][0])[0]); L=open(i,newline='').read().split('\n'); ki=[n for n,l in enumerate(L) if l.startswith('#! walk kind')][int(k)]+1; cr=L[ki].endswith('\r'); it=[]
for q in L[ki].rstrip('\r').split(' ')[3:]:
	m=re.match(r'(.*\.)(\d+)([a-z]?)\+(\d+)$',q); it+=['%s%d%s'%(m[1],int(m[2])+z,m[3]) for z in range(int(m[4]))] if m else [q]
assert sorted(O)==list(range(len(it))); L[ki]='#! walk tris '+' '.join(it[a] for a in O)+('\r' if cr else ''); open(o,'w',newline='').write('\n'.join(L)); print('set',len(it))
