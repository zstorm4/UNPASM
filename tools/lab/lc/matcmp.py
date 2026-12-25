# matcmp.py <our .wld> <designers' .wld> <texture>... : the full material records of the first triangle pair using the texture: fields that differ (offset, both words)
import sys,struct; U=struct.unpack_from; BONE=176
def mats(p):
	a=open(p,'rb').read(); nB,nV,nL,nP,nO,nF,nS,nSh=U('<8H',a,32); o=132+nB*176+nL*228
	for i in range(nO): o+=112+U('<I',a,o+68)[0]
	o+=nF*44
	for i in range(nSh): o+=88+U('<I',a,o+68)[0]
	o+=nV*74792+nP*124; R=[]
	for s in range(nS):
		nm,nv,ni=U('<3I',a,o+20); o+=48; q=o; o+=nm*1692; V=o; o+=nv*188; I=o; o+=ni*20
		for i in range(nm):
			m=a[q+i*1692:q+(i+1)*1692]; fi,n=U('<2I',m,4+4*380); C=[tuple(round(x,1) for x in U('<3f',a,V+188*U('<I',a,I+20*k)[0])) for k in range(fi,fi+min(n,3))]; R.append((m,C,n//3,s))
	return R
A,B=mats(sys.argv[1]),mats(sys.argv[2])
for t in sys.argv[3:]:
	for X,n in ((B,"designers'"),(A,'ours')):
		for m,C,k,s in X:
			if m[8:24].split(b'\0')[0].decode('latin1').lower()==t: print(n,t,'seg',s,'tris',k,C[0],{i:('%08x'%U('<I',m,i)[0],round(U('<f',m,i)[0],3)) for i in list(range(0,8,4))+list(range(4+16*10,4+380,4))+list(range(1524,1692,4)) if U('<I',m,i)[0] and not 1524<=i<1532})
