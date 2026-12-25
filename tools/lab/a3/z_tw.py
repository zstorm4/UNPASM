import sys,struct,collections
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
P0,P1='../a2/s145ape/grdccolos00.ape','../a2/s145ape/grdccolos01.ape'
SZ=sizes(P0);A=rd(P0);SZ=sizes(P1);B=rd(P1);raw=bytearray(open(P1,'rb').read())
# offsets of B's index arrays
nb,nv,nl,np,no,nf,ns,nsh=struct.unpack_from('<8H',raw,32);o=132+nb*SZ[0]+nl*SZ[1]+no*SZ[2]+nf*SZ[3]+nsh*SZ[4]+nv*74792+np*124;off=[]
for s in range(ns):
	sk,m,v,x=struct.unpack_from('<4I',raw,o+16);o+=48+m*1692+v*188;off.append(o);o+=x*20
key=lambda v:tuple(round(q,2)+0.0 for q in struct.unpack_from('<3f',v,0))+tuple(round(q,3)+0.0 for q in struct.unpack_from('<2f',v,40))
name=lambda m:m[8:24].split(b'\0')[0].decode()
rot=lambda t:min(t[j:]+t[:j] for j in range(3))
done=0
for sb,(nm,sk,M,V,I) in enumerate(B):
	for m in M:
		if name(m)!='trdccolosl3': continue
		f,n=struct.unpack_from('<2I',m,1524);T=[[key(V[i]) for i in I[f+q:f+q+3]] for q in range(0,n,3)]
		C=[(sa,a) for sa,(na,ska,MA,VA,IA) in enumerate(A) if na==nm for a in MA if name(a)=='trdccolosy3' and struct.unpack_from('<2I',a,1524)[1]==n]
		for sa,a in C:
			VA,IA=A[sa][3],A[sa][4];fa,_=struct.unpack_from('<2I',a,1524);TA=[[key(VA[i]) for i in IA[fa+q:fa+q+3]] for q in range(0,n,3)]
			H=collections.defaultdict(list);[H[rot(tuple(t))].append(k) for k,t in enumerate(T)]
			try:
				new=[]
				for t in TA: k=H[rot(tuple(t))].pop(0);j=T[k].index(t[0]);new+=[I[f+k*3+(j+q)%3] for q in range(3)]
			except IndexError: print('seg',sb,nm,n//3,'no match with',sa);continue
			ch=sum(new[q:q+3]!=I[f+q:f+q+3] for q in range(0,n,3));print('seg',sb,nm,n//3,'from',sa,'faces changed',ch)
			for q,i in enumerate(new): struct.pack_into('<I',raw,off[sb]+(f+q)*20,i)
			break
open('tw/in/grdccolos01.ape','wb').write(raw)
