import sys, collections
sys.path.insert(0,'.'); import spare
T=sys.argv[1]; R=spare.load('sec_ret.tsv'); shown=0; c=collections.Counter()
for n in sorted(R):
	a=open('ret_raw/%s.ape'%n,'rb').read(); b=open('raw_%s/%s.ape'%(T,n),'rb').read()
	if a==b or len(a)!=len(b): continue
	cov=bytearray(len(a)); cov[0:136]=b'\1'*136
	secs=sorted((o,bb,k) for k,o,bb in R[n] if k!='file')
	for o,bb,k in secs: cov[o:o+bb]=b'\1'*bb
	i=0
	while i<len(a):
		if cov[i]==0 and a[i]!=b[i]:
			# the gap's extent
			s=i
			while s>0 and cov[s-1]==0: s-=1
			e=i
			while e<len(a) and cov[e]==0: e+=1
			prev=[k for o,bb,k in secs if o+bb==s]; nxt=[k for o,bb,k in secs if o==e]
			key=(prev[0] if prev else '?', nxt[0] if nxt else ('EOF' if e==len(a) else '?'))
			c[key]+=1
			if shown<25 and c[key]<=3: shown+=1; print(n,'gap 0x%x-0x%x'%(s,e),key,'ret',a[s:e][:40].hex(),'ours',b[s:e][:40].hex())
			i=e
		else: i+=1
for k,v in c.most_common(): print(v,k)
