# artalpha.py <texture>... : top-left alpha (and the other corner's) of our input TGA and of every art TGA of that name. The art is only read, to compare: no value is taken from it.
import sys,os,struct,glob
def px(p):
	t=open(p,'rb').read(); ty,W,H,bp,de=t[2],t[12]|t[13]<<8,t[14]|t[15]<<8,t[16]//8,t[17]; o=18+t[0]
	if t[1]: o+=(t[5]|t[6]<<8)*((t[7]+7)//8)
	if ty not in (2,10) or bp not in (3,4): return 'type %d %d bit'%(ty,bp*8)
	want=sorted({0,(H-1)*W}); got={}
	if ty==2:
		for k in want: got[k]=t[o+k*bp:o+k*bp+bp]
	else:
		i=0
		while i<W*H and len(got)<len(want):
			h=t[o]; o+=1; n=(h&127)+1
			for k in want:
				if i<=k<i+n: q=o if h&128 else o+(k-i)*bp; got[k]=t[q:q+bp]
			o+=bp if h&128 else n*bp; i+=n
	f=lambda b:(b[3] if bp==4 else 'no alpha',(b[2],b[1],b[0])); a,b=f(got[0]),f(got[(H-1)*W]); 
	if not de&0x20: a,b=b,a
	return '%dx%d top-left A %s RGB %s | bottom-left A %s'%(W,H,a[0],a[1],b[0])

import re
_A={}
for r,d,fs in os.walk('D:/UNPASM/PASM/Art'):
	for x in fs:
		if x.lower().endswith('.tga'): _A.setdefault(x[:-4].lower(),[]).append(os.path.join(r,x))
def alphas(n):
	o=[]
	for p in _A.get(n,[]):
		q=re.search(r'top-left A (\d+|no alpha)',px(p)); o.append(int(q[1]) if q and q[1].isdigit() else 'none')
	return o
