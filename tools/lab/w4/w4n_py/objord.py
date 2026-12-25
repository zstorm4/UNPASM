# objord.py <lists> <out> [-v]: one order of the objects from all lists; what goes against it; objects that lie into each other in a list
import sys,re,collections
L=[]; mix=collections.Counter(); 
for l in open(sys.argv[1]):
	k,tex,two,s=l.rstrip('\n').split('\t'); L.append((k,tex,[(o,int(a),int(b),int(n)) for o,a,b,n in (re.match(r'(\S+?):(\d+)-(-?\d+):(\d+)',z).groups() for z in s.split(' ') if z)]))
To=collections.defaultdict(collections.Counter)
for k,tex,q in L:
	q=[z for z in q if z[0]!='?' and z[2]>=0]
	for i in range(len(q)):
		for j in range(i+1,len(q)):
			a,b=q[i],q[j]
			if a[2]<b[1]: To[a[0]][b[0]]+=1
			else: mix[(a[0],b[0])]+=1; To[a[0]][b[0]]+=0.2		# (into each other: a hint only)
for a in {o for k,t,q in L for o,*r in q}: To[a]
obs={o for k,t,q in L for o,*r in q if o!='?'}; num=lambda o:int(o) if o.isdigit() else 5000
clash=[(a,b,To[a][b],To[b][a]) for a in To for b in list(To[a]) if To[b].get(a,0)>=1 and To[a][b]>=1 and a<b]
print(len(obs),'objects;',len(clash),'pairs both ways:',clash[:40]); print('into each other:',len(mix),mix.most_common(12))
# greedy topological: the one the least weight holds back, then by the sibling's number
left=set(obs); order=[]; W={o:sum(To[a].get(o,0) if To[a].get(o,0)>To[o].get(a,0) else 0 for a in obs) for o in obs}
pos=None; bad=0
while left:
	m=min(W[o] for o in left); c=[o for o in left if W[o]==m]; bad+=m>0.9
	c.sort(key=lambda o:(num(o),o)); o=c[0]; left.discard(o); order.append(o)
	for b in To[o]:
		if b in left and To[o][b]>To[b].get(o,0): W[b]-=To[o][b]
	W={k:(0 if abs(v)<1e-6 else v) for k,v in W.items()}
print('held back though taken',bad); open(sys.argv[2],'w').write('\n'.join(order)); print(' '.join(order)[:1500])
