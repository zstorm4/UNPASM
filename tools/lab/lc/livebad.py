# livebad.py <world>... : the colour blocks of the live master's pages unlike retail's, "page:x,y" -> tmp/lb_<world>.txt
import sys,re,lmdiff
g,r=lmdiff.rd(lmdiff.R); h,q=lmdiff.rd('live.mst')
for w in sys.argv[1:]:
	o=[]
	for l in open('ret/%s/pages.txt'%w):
		n,W,H,nm=l.split(); k=nm+w[3:]+'.tga'; a,b=g(k),h(k) if k in q else b''
		if len(a)!=len(b): print(w,k,'size'); continue
		for i in range((len(a)-128)//16):
			if a[128+i*16+8:144+i*16]!=b[128+i*16+8:144+i*16]: o.append('%s:%d,%d'%(n,i%(int(W)//4)*4,i//(int(W)//4)*4))
	open('tmp/lb_%s.txt'%w,'w').write('\n'.join(o)); print(w,'live blocks unlike',len(o))
