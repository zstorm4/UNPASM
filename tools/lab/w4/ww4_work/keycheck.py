# keycheck.py <output of lmjoint -whole -v>: from the end, do the kinds' triangles fit the volume keys by count
import sys,re,itertools
F={};K=[]
for l in open(sys.argv[1],errors='replace'):
	m=re.match(r'\s+volumes by their keys: (.*)',l)
	if m: F={int(a):int(b) for a,b in(q.split(':') for q in m.group(1).split())}
	m=re.match(r'\s+kind (\d+) (.*?) \((\d+)\) shader (\d+) two (\d) flags (\w+) touches: (.*)',l)
	if m: K.append(dict(no=int(m.group(1)),tex=m.group(2),n=int(m.group(3)),sh=int(m.group(4)),two=int(m.group(5)),fl=m.group(6),T=[([int(v) for v in a.split(',') if v],int(c)) for a,c in re.findall(r'\[([\d,]*)\]x(\d+)',m.group(7))]))
def fits(k,p0):
	N=k['n']*(2 if k['two'] else 1); bad=[]
	mf=[]
	for t,c in k['T']: mf+= [max([F.get(v,0) for v in t] or [0])]*c
	for d in sorted(set(F.values())):
		if p0<d<p0+N:
			late=sum(1 for x in mf if x>=d); 
			if k['two']: continue
			if late>N-(d-p0): bad.append((d,late,N-(d-p0)))
		if d>=p0+N and any(x>=d for x in mf) and not k['two']: bad.append((d,sum(1 for x in mf if x>=d),0))
	return bad
print('keys',sorted(F.items(),key=lambda q:q[1])); TR={2,5,8,16,18,20,21,22,23,29,30,31}
S={}
for k in K: S.setdefault((k['tex'],k['sh'],k['two']),[]).append(k)
for q,L in S.items():
	if len({k['fl'] for k in L})>1: print('same but for flags:',q,[(k['no'],k['n'],k['fl']) for k in L])
p=0
for k in reversed(K):
	if p>max(F.values()): break
	print('from',p,'kind',k['no'],k['tex'],k['n'],'flags',k['fl'],'shader',k['sh'],'OK' if not fits(k,p) else 'too many late ones (at key, late, room): %s'%fits(k,p)[:4]); p+=k['n']*(2 if k['two'] else 1)
