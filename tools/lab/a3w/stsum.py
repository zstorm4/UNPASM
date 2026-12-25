import collections,sys
c=collections.defaultdict(collections.Counter);vol=collections.defaultdict(lambda:[0,0]);ex=0
for l in open(sys.argv[1]):
	w,v,m,t,n,i,d,f,two,ns=l.rstrip('\n').split('\t');n=int(n)
	k='two-sided' if two=='1' else '<12' if n<12 else 'stripped'
	r='short' if n!=int(i) else 'drawn+verts' if d=='1' and f=='1' else 'drawn, verts other' if d=='1' else 'wrong'
	c[('MP ' if 'multi' in w else 'SP ')+k][r]+=1
	vol[(w,v)][d!='1']+=1
for k in sorted(c): print(k,dict(c[k]))
for s in('MP','SP'): 
	q=[x for (w,v),x in vol.items() if ('multi' in w)==(s=='MP')];print(s,'volumes',len(q),'every list right',sum(x[1]==0 for x in q),'one wrong',sum(x[1]==1 for x in q),'2-3 wrong',sum(x[1] in(2,3) for x in q))
