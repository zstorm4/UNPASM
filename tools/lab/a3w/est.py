import collections,sys;sys.path.insert(0,'.')
st=dict((l.split('\t')[0],l.rstrip('\n').split('\t')[1:]) for l in open('vfine.tsv'))
v=collections.defaultdict(collections.Counter);
for l in open('lists.tsv'):
	a=l.rstrip('\n').split('\t');v[a[0]][a[5]]+=1
c=collections.Counter()
for n in st:
	s=v[n];bad=set(s)-{'SAME','same_seq_other_idx'}
	k='only SAME' if set(s)=={'SAME'} else 'seq all right, other index' if not bad else 'one or more lists differ'
	c[(('MP ' if 'multi' in n else 'SP ')+k,st[n][0])]+=1
	if k=='only SAME' and st[n][0]=='DIFF': 
		for x in st[n][2].split(): c['  onlySAME '+x.split(':')[0]]+=1
for k,x in sorted(c.items(),key=str): print(k,x)
w=collections.Counter()
for n in st:
	b=[k for k in v[n] if k not in('SAME','same_seq_other_idx')]
	if b: w[sum(v[n][k] for k in b)]+=1
print('volumes by number of lists wrong',sorted(w.items())[:20])
