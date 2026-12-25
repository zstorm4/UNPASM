# lorder.py <our .wld> <designers' .wld> [out .wld] : our lights matched one for one with the designers' (type, place / direction, lightmap flags); the values that differ;
# whether the orders agree over the lights the bake reads (flag 0x20); with an out file: ours written with its light records in the designers' order, nothing else changed.
import sys,struct
def rd(p):
	a=open(p,'rb').read(); nb,nv,nl=struct.unpack_from('<3H',a,32); o=132+nb*BONE; return a,o,[a[o+i*228:o+i*228+228] for i in range(nl)]
BONE=int(__import__('os').environ.get('BONE','0')) or 176
def lt(r):
	t=struct.unpack_from('<I',r,0)[0]; f=struct.unpack_from('<13f',r,20); fl,mo,co=struct.unpack_from('<IIf',r,72); return dict(t=t,n=r[4:20].split(b'\0')[0].decode('latin1'),r=f[0],pos=f[1:4],dir=f[4:7],col=f[7:10],i=f[10],sp=f[11:13],fl=fl,mo=mo,id=struct.unpack_from('<H',r,164)[0])
if __name__=='__main__':
	a,oa,A=rd(sys.argv[1]); b,ob,B=rd(sys.argv[2]); LA=[lt(x) for x in A]; LB=[lt(x) for x in B]; used={}; m=[None]*len(LB)
	def key(l,h): return (l['t']==h['t'],(l['fl']&0x30)==(h['fl']&0x30),l['n'][:15]==h['n'][:15],sum((x-y)**2 for x,y in zip(l['pos'],h['pos']))<1e-4 and sum((x-y)**2 for x,y in zip(l['dir'],h['dir']))*(l['t'] in(0,2))<1e-3)
	for lim in (4,3):
		for j,l in enumerate(LB):
			if m[j] is not None: continue
			C=[(sum(key(l,h)),-sum(abs(x-y) for x,y in zip(l['col']+(l['i'],l['r']),h['col']+(h['i'],h['r']))),-i) for i,h in enumerate(LA) if i not in used and key(l,h)[0] and key(l,h)[3]]
			if C and max(C)[0]>=lim: i=-max(C)[2]; m[j]=i; used[i]=j
	print('ours',len(LA),'designers',len(LB),'matched',len(used)); F=lambda l:{k:v for k,v in l.items() if k!='n'}
	for j,l in enumerate(LB):
		if m[j] is None: print('  not in ours: #%d'%j,l); continue
		h=LA[m[j]]; d=[k for k in ('r','pos','col','i','fl','id','mo') if l[k]!=h[k]]+(['dir'] if l['t'] in (0,2) and l['dir']!=h['dir'] else [])+(['sp'] if l['t']==0 and l['sp']!=h['sp'] else [])
		if d and (l['fl']&0x20 or h['fl']&0x20): print('  #%d %s designers / ours:'%(j,l['n']),*['%s %s / %s'%(k,l[k],h[k]) for k in d])
	for i,h in enumerate(LA):
		if i not in used: print('  only in ours: #%d'%i,h)
	O=[x for x in m if x is not None]; bk=[x for x in O if LA[x]['fl']&0x20]; kp=[x for x in O if not LA[x]['fl']&0x10]
	print('baked lights in the designers\' order:',bk==sorted(bk),'| kept lights already in it:',kp==sorted(kp))
	if len(sys.argv)>3:
		O=O+[i for i in range(len(LA)) if i not in used]
		if '-kept' in sys.argv: it=iter(sorted(x for x in O if not LA[x]['fl']&0x10)); O=[x if LA[x]['fl']&0x10 else next(it) for x in O]	# (the kept ones in their compiled order, on their places)
		c=a[:oa]+b''.join(A[i] for i in O)+a[oa+228*len(A):]; assert len(c)==len(a); open(sys.argv[3],'wb').write(c)
	k=[x for x in O if x<len(LA) and not LA[x]['fl']&0x10 and LA[x]['t']!=3]; bad=[(LA[p]['n'],LA[q]['n']) for p,q in zip(k,k[1:]) if q<p]
	print('kept (no ambient) in it:',not bad,bad[:6])
