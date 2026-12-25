# w4ord.py <world> <list>: W4's stored order of a list (st2) as items of the kind, from x/show.txt
import sys,re
w,key=sys.argv[1:3]; W=None; on=False; st=[];l0=[]
for l in open('x/show.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0]=='L': on=q[1]==key
	elif on and q[0]=='rs': st+=[int(z) for z in q[1].split()]
	elif on and q[0]=='rl': l0=[int(z) for z in q[1].split()]
	elif on and q[0]=='in': cur=[int(z) for z in q[1].split()]
Want=l0+[z for z in st if z>=0]
line=[l for l in open('st2/%s.txt'%w) if l.startswith('#! listorder %s '%key)][-1].split()[3:]
O=[]
for r in line:
	m=re.match(r'(\d+)(?:-(\d+))?(?:\.(\d))?$',r); a=int(m[1]); b=int(m[2]) if m[2] else a
	O+=[(z,m[3]) for z in (range(a,b+1) if b>=a else range(a,b-1,-1))]
print(len(Want),len(O),len(cur)); it=[Want[z] for z,c in O]
open('x/w4_%s.txt'%key,'w').write(' '.join(map(str,it))); u=[]
for z in it:
	if z not in u: u.append(z)
print('items',len(u),'apart',sum(1 for z in u if it.count(z)>1 and max(i for i,q in enumerate(it) if q==z)-min(i for i,q in enumerate(it) if q==z)>=it.count(z)))
if len(sys.argv)>3: print(it)
