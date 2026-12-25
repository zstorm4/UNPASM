import re,sys,collections
w=sys.argv[1]; H={}; k=None
for l in open('x/show.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0]=='L': k=q[1]; H[k]={'cost':q[3]}
	elif q[0] in('ix','wx') and not q[1].startswith('lo '): H[k][q[0]]=[(int(a.split(':')[0]),tuple(map(int,a.split(':')[1].split(',')))) for a in q[1].split()]
	elif q[0]=='pk': H[k]['pk']={int(z) for z in q[1].replace('|',' ').split()}
S={}
for l in open('st2/%s.txt'%w): q=l.split(); S[q[1]+' '+q[2]]=q[3:]
for k,h in H.items():
	a=S.get('listorder '+k)
	if not a: print(k,'cost',h['cost'],'no store'); continue
	W=h['wx']; mine=collections.defaultdict(list)
	for it,t in h['ix']: mine[tuple(sorted(t))].append((it,t))
	n=0; bad=[]
	for r in a:
		m=re.match(r'(\d+)(?:-(\d+))?(?:\.(\d))?$',r); x=int(m[1]); y=int(m[2]) if m[2] else x; c=int(m[3] or 0)
		for z in (range(x,y+1) if y>=x else range(x,y-1,-1)):
			it,t=W[z]; t=t[c:]+t[:c]; n+=1; me=mine[tuple(sorted(t))]
			if t not in [q[1] for q in me]: bad.append((it,t,me[0][1],it in h['pk']))
	print(k,'cost',h['cost'],n,'corners apart',len(bad),bad[:4])
print('-- piece order')
for k,h in H.items():
	a=S.get('listorder '+k)
	if not a: continue
	W=h['wx']; mine=collections.defaultdict(list); his=collections.defaultdict(list)
	for it,t in h['ix']: mine[it].append(tuple(sorted(t)))
	for r in a:
		m=re.match(r'(\d+)(?:-(\d+))?(?:\.(\d))?$',r); x=int(m[1]); y=int(m[2]) if m[2] else x
		for z in (range(x,y+1) if y>=x else range(x,y-1,-1)): his[W[z][0]].append(tuple(sorted(W[z][1])))
	b=[(it,mine[it],his[it]) for it in mine if mine[it]!=his[it]]
	if b: print(k,'cost',h['cost'],len(b),b[:3])
