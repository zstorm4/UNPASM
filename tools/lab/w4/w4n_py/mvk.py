# mvk.py <in df> <out df> <kind number> <op>...: ops on the kind's items: "68>61" (move 68 to stand before 61), "68r1" (begin at the corner after)
import sys,re
i,o,k=sys.argv[1:4]; L=open(i,newline='').read().split('\n'); ki=[n for n,l in enumerate(L) if l.startswith('#! walk kind')][int(k)]+1; cr=L[ki].endswith('\r'); it=[]
for q in L[ki].rstrip('\r').split(' ')[3:]:
	m=re.match(r'(.*\.)(\d+)([a-z]?)\+(\d+)$',q)
	if m: it+=['%s%d%s'%(m[1],int(m[2])+z,m[3]) for z in range(int(m[4]))]
	else: it.append(q)
V=dict(enumerate(it)); O=list(V)
for op in sys.argv[4:]:
	if '>' in op: a,b=map(int,op.split('>')); O.remove(a); O.insert(O.index(b) if b in O else len(O),a)
	else:
		a,r=map(int,op.split('r')); v=V[a]
		if v[0]=='P': c=v[1:].split(','); V[a]='P'+','.join(c[r:]+c[:r])
		else: V[a]=v[:-1]+'abc'[('abc'.index(v[-1])+r)%3]
L[ki]='#! walk tris '+' '.join(V[a] for a in O)+('\r' if cr else ''); open(o,'w',newline='').write('\n'.join(L)); print(len(it),'items',[V[int(re.split('[>r]',op)[0])] for op in sys.argv[4:]])
