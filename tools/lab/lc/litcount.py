# litcount.py <folder of .wld> <world>... : lighting pasm computes outside the pages, exactly: vertex-lit colour bytes off (wmasked's pieces) and each placed object's colours unlike retail's (init block), none rounded
import sys,struct,os; U=struct.unpack_from; import geocmp
def rd(p):
	a=open(p,'rb').read(); h=U('<11I',a,0); a=a[h[9]:h[9]+h[10]]; B=16; R=[]
	for i in range(U('<I',a,0)[0]):
		o=B+64*i; ty,sh=U('<2I',a,o)
		if ty!=6: R.append((ty,'',[])); continue
		k=B+sh; q=B+U('<I',a,k)[0]; nm=a[q:a.index(b'\0',q)].decode(); ps=B+U('<I',a,k+52)[0]; S=[]
		for c in range(a[k+48]):
			vb,n,pt=U('<2HI',a,ps+8*c); S.append(a[B+pt:B+pt+4*n] if pt else b'')
		R.append((ty,nm,S))
	return R
if __name__=='__main__':
	for w in sys.argv[2:]:
		A=rd('D:/unpasm-source/Output/allbytes/ret/%s.wld'%w); C=rd(sys.argv[1]+'/%s.wld'%w); O,_=geocmp.rd('%s/ctl/%s.wld'%(w,w)); tot=bad=by=no=ob=0; L=[]
		for i,(x,y) in enumerate(zip(A,C)):
			if not x[2]: continue
			no+=1; n=b=t=m=0
			for s,r in zip(x[2],y[2]):
				t+=len(s)//4
				for j in range(0,len(s),4):
					d=[abs(p-q) for p,q in zip(s[j:j+4],r[j:j+4])]
					if any(d): n+=1; b+=sum(q>0 for q in d); m=max(m,max(d))
			tot+=t; bad+=n; by+=b
			if n: ob+=1; L.append((n,t,b,m,x[1],i))
		print('%s objects lit %d, colours %d; off: %d colours (%d bytes) on %d objects'%(w,no,tot,bad,by,ob))
		for n,t,b,m,nm,i in sorted(L,reverse=True)[:12]: print('   %s #%d %s: %d of %d colours, %d bytes, largest step %d'%(nm,i,[round(v,1) for v in O[i][2][9:]] if i<len(O) else '',n,t,b,m))
