# texeq.py <master a> <master b> <texture or name=other name>... : the compiled texture entries byte for byte
import sys,lmdiff
a,ra=lmdiff.rd(sys.argv[1]); b,rb=lmdiff.rd(sys.argv[2])
for t in sys.argv[3:]:
	x,y=(t.split('=')*2)[:2]; p,q=a(x+'.tga'),b(y+'.tga'); print(t,len(p),len(q),'EQUAL' if p==q else 'bytes different %s at %s'%(sum(i!=j for i,j in zip(p,q)),[i for i in range(min(len(p),len(q))) if p[i]!=q[i]][:12]))
