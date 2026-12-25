# toks.py <df> <kind> <n,...> [n=token|n=- ...] [out]: a kind's items as written; with changes, written out
import sys,re
i,k=sys.argv[1],int(sys.argv[2]); L=open(i,newline='').read().split('\n'); ki=[n for n,l in enumerate(L) if l.startswith('#! walk kind')][k]+1; cr=L[ki].endswith('\r'); it=[]
for q in L[ki].rstrip('\r').split(' ')[3:]:
	m=re.match(r'(.*\.)(\d+)([a-z]?)\+(\d+)$',q); it+=['%s%d%s'%(m[1],int(m[2])+z,m[3]) for z in range(int(m[4]))] if m else [q]
print(L[ki-1].strip(),len(it),[(int(n),it[int(n)]) for n in sys.argv[3].split(',')]); C=[a for a in sys.argv[4:] if re.match(r'\d+=',a)]
if C:
	for a in C: n,t=a.split('=',1); it[int(n)]=None if t=='-' else t
	L[ki]='#! walk tris '+' '.join(x for x in it if x)+('\r' if cr else ''); open(sys.argv[-1],'w',newline='').write('\n'.join(L)); print('written',sys.argv[-1])
