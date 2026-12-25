# runs.py <whole .wld> <sib spec> <seg>.<kind> ... : the kind's order as runs: which object of the sibling, its numbers, at which corner
import sys,os; ARGV=sys.argv[:]; sys.argv=[ARGV[0],ARGV[1],ARGV[2],'-','-','x/none.wld','0']
import io,contextlib
src=open('D:/unpasm-source/Output/meshwork/w3m/py/sib4.py').read().split("f=bytearray(open(a,'rb')")[0]
exec(src)
segs=wldsrc.load(a)
for ks in ARGV[3:]:
	si,mi=map(int,ks.split('.')); s=segs[si]; t=s.mats[mi]; tex=t.raw[8:24].split(b'\0')[0].lower().decode('latin1'); P=[struct.unpack('<3f',x) for x in s.pos]; R=[]
	for z,n in enumerate(range(t.first,t.first+t.num,3)):
		T=[P[i] for i in s.ix[n:n+3]]; g=find(tex,T); c=CL.get((mi,z)) if False else None
		mi0=None
		if g:
			h=[y for y in g if y[0] not in [q[1] for q in R]] or g; R.append((str(SB[h[0][0]][1]),h[0][0],h[0][1]))
		else:
			R.append(('-',None,0))
	# copies
	key=[k for k in CL if k[0]==si*0+mi]
	out=[]; 
	for z,(o,i,r) in enumerate(R):
		if o=='-':
			c=CL.get((si,mi,z))
			if c: o='c%d.%d'%(c[0],CLS[c[0]][0]); i=c[1]; r=c[2]
		if out and out[-1][0]==o and (i is None or out[-1][3]<i): out[-1][3]=i; out[-1][4]+=1; out[-1][5]+=r!=0
		else: out.append([o,z,i,i,1,int(r!=0)])
	print(ks,tex,t.num//3,'runs',len(out)); print('  '+' | '.join('%s:%s-%s n%d%s'%(x[0],x[2],x[3],x[4],' t%d'%x[5] if x[5] else '') for x in out)[:3500])
