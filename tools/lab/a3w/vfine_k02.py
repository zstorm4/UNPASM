# vfine.py : each volume mesh of the live master against retail's, pasm's memory bytes left out, in finer kinds. -> vfine_k02.tsv
import sys,os,collections,struct
os.chdir('../..'); sys.path.insert(0,'.'); import spare
src=open('masked2.py').read(); src=src[:src.index('import struct as _st')].replace("tags = sys.argv[1:]; R = spare.load('sec_ret.tsv')","")
exec(src)
R=spare.load('a3w/work/sec_ret.tsv');L=spare.load('a3w/work/sec_k02.tsv')
VBT={0:(36,None,12,24,28),1:(44,None,12,24,28),2:(48,12,24,36,40),3:(56,12,24,36,40),5:(16,None,None,12,None),6:(24,None,None,12,16),7:(52,None,12,24,28)}
out=open('a3w/work/vfine_k02.tsv','w');W=collections.defaultdict(collections.Counter);K=collections.Counter()
for n in sorted(L):
	a=open('a3w/work/ret/%s.ape'%n,'rb').read();b=open('a3w/work/k02v/%s.ape'%n,'rb').read();w=n[:-5]
	if len(a)!=len(b):
		ca=collections.Counter(k for k,o,s in R[n]);cb=collections.Counter(k for k,o,s in L[n]);c={k:cb[k]-ca[k] for k in ca|cb if ca[k]!=cb[k]}
		sa=collections.Counter();sb=collections.Counter()
		for k,o,s in R[n]: sa[k]+=s
		for k,o,s in L[n]: sb[k]+=s
		c2={k:sb[k]-sa[k] for k in sa|sb if sa[k]!=sb[k] and k!='file'}
		out.write('%s\tSIZE\t%d\t%s\n'%(n,len(b)-len(a),' '.join('%s:%+d'%x for x in sorted(c2.items()))));W[w]['SIZE']+=1;continue
	if a==b: out.write('%s\tEXACT\t\t\n'%n);W[w]['EXACT']+=1;continue
	m=maskof(a,R[n]);km=kindmap(R[n],len(a));c=collections.Counter()
	vbs=[]
	for k,o,s in R[n]:
		if k=='vertex buffer':
			cnt,st=struct.unpack_from('<IH',a,o+8);info=struct.unpack_from('<b',a,o+24)[0];vo=struct.unpack_from('<I',a,o+44)[0];vbs.append((vo,cnt,st,info))
	msec=[(o,s) for k,o,s in R[n] if k=='material']
	for i in range(len(a)):
		if a[i]!=b[i] and not m[i]:
			k=km[i]
			if k=='vertices':
				for vo,cnt,st,info in vbs:
					if vo<=i<vo+cnt*st:
						f=(i-vo)%st;s2,ww,nr,co,tc=VBT.get(info,(0,None,None,99,None)); k='v.pos' if f<12 else 'v.norm' if nr is not None and nr<=f<nr+12 else 'v.col' if co<=f<co+4 else 'v.uv';break
			elif k=='material':
				for o,s in msec:
					if o<=i<o+s: k='mtl+%d'%((i-o)&~3);break
			c[k]+=1
	if not c: out.write('%s\tMEM\t\t\n'%n);W[w]['MEM']+=1;continue
	W[w]['DIFF']+=1
	for k in c:K[k]+=1
	out.write('%s\tDIFF\t%d\t%s\n'%(n,sum(c.values()),' '.join('%s:%d'%x for x in sorted(c.items()))))
out.close()
t=collections.Counter()
for w in W: print(w,dict(W[w])); t+=W[w]
print(t);print(K.most_common(60))
