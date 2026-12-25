# wm.py : compiled volume meshes parsed (vertex records, clusters, strips, collision)
import struct
U16=lambda a,o:struct.unpack_from('<H',a,o)[0]
U32=lambda a,o:struct.unpack_from('<I',a,o)[0]
VT={0:(12,24,28,1),1:(12,24,28,2),2:(24,36,40,1),3:(24,36,40,2),5:(None,12,None,0),6:(None,12,16,1),7:(12,24,28,3)}
def cs(a,o):
	e=a.find(b'\0',o); return a[o:e].decode('latin1')
class M: pass
def tex(a,o):
	if not o: return ''
	n=U16(a,o+24); return cs(a,n) if n else ''
def load(p):
	a=open(p,'rb').read(); m=M(); m.a=a
	nm=a[68]; m.ntree=a[69]; mt=U32(a,120); tr=U32(a,124); mis=U32(a,132)
	m.box=a[32:56]; m.sph=a[16:32]; m.seg=a[U32(a,104):U32(a,104)+16*1]
	m.vbs=[];n=U32(a,mis+28)
	for i in range(a[mis+2]):
		v=n+48*i; m.vbs.append(dict(n=U32(a,v+8),st=U16(a,v+12),lmc=U16(a,v+14),lmo=U32(a,v+16),bas=U32(a,v+20),inf=a[v+24],o=U32(a,v+44)))
	ic=U32(a,mis+36);ib=U32(a,mis+40);m.ibs=[]
	for i in range(a[mis+3]):
		c=U16(a,ic+2*i);o=U32(a,ib+4*i);m.ibs.append(struct.unpack_from('<%dH'%c,a,o))
	m.mats=[]
	for i in range(nm):
		o=mt+72*i;x=M();x.lr=U32(a,o);x.sr=U32(a,o+4);x.shader=(a[o+8],a[o+9],U16(a,o+10));x.avg=a[o+56:o+68];x.tint=a[o+44:o+56];x.rad=a[o+36]
		x.key=a[o+40:o+44]
		p=U32(a,o+16);co=U32(a,p);cc=U32(a,p+4);x.cl=[]
		x.layers=tex(a,U32(a,x.sr)) if U32(a,x.sr)<len(a) else ''
		x.lms=[]
		q=x.lr+40
		while U32(a,q)!=0xffffffff: x.lms.append((tex(a,U32(a,q)),U32(a,q+4),U32(a,q+8)));q+=12
		for c in range(cc):
			k=co+24*c;d=M();ns=U16(a,k);d.flags=a[k+2];d.vb=a[k+4];d.ib=a[k+5];d.lod=a[k+7];d.list=(U16(a,k+12),U16(a,k+14));so=U32(a,k+20)
			d.strips=[(a[so+8*s],U16(a,so+8*s+2)) for s in range(ns)]
			x.cl.append(d)
		m.mats.append(x)
	m.coll=[]
	for t in range(m.ntree):
		o=tr+68*t;nn=U16(a,o+6);no=U32(a,o+8)
		for k in range(nn):
			q=no+16*k;pk=U32(a,q);td=U32(a,q+4)
			if not pk: continue
			np=a[q+12]
			for p in range(np):
				z=pk+8*p;st=U16(a,z+4);vb=a[z+6];nt=a[z+7]
				for i in range(nt): m.coll.append((k,p,U16(a,z),U16(a,z+2),vb)+struct.unpack_from('<3H',a,td+2*(st+3*i)))
	return m
def vkey(m,vb,i,uv=True):
	v=m.vbs[vb];o=v['o']+i*v['st'];a=m.a;n,c,t,tc=VT[v['inf']]
	return a[o:o+12]+(a[o+t:o+t+8*tc] if uv and t else b'')
def pos(m,vb,i): 
	v=m.vbs[vb];return struct.unpack_from('<3f',m.a,v['o']+i*v['st'])
def seqs(m,c):
	"strip/list structure of a cluster as index tuples"
	ib=m.ibs[c.ib];r=[]
	if c.list[0]: r.append(('L',ib[c.list[1]:c.list[1]+3*c.list[0]]))
	for n,s in c.strips: r.append(('S',ib[s:s+n+2]))
	return r
def tris(m,c):
	ib=m.ibs[c.ib];r=[]
	for t in range(c.list[0]): n=c.list[1]+3*t;r.append((ib[n],ib[n+1],ib[n+2]))
	for nt,s in c.strips:
		for t in range(nt):
			x,y,z=ib[s+t:s+t+3]
			if x==y or y==z or x==z: continue
			r.append((x,y,z) if t%2==0 else (y,x,z))
	return r
