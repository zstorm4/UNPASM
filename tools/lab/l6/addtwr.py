# addtwr.py : sim2\ = sim\ with the two guard towers (gom_ctytwr1) as lit list triangles and pages 031 / 032 in the lightmap file
import csv,gzip,struct,sys,re
def rd(p):
    f=open(p,'rb'); h=f.read(0x6C); n=struct.unpack_from('<8I',h,0)[3]; e=f.read(n*36); r={}
    for i in range(n):
        b=e[i*36:i*36+36]; w=struct.unpack('<5I',b[16:36]); r[b[:16].split(b'\0')[0].decode('latin1').lower()]=w
    return f,r
def page(fr,k):
    f,r=fr; w=r[k]; f.seek(w[1]); d=f.read(w[2])[128:]; W=H=256; o=bytearray(W*H*3)
    for b in range(W*H//16):
        c0,c1,bits=struct.unpack_from('<HHI',d,b*16+8); P=[]
        for c in (c0,c1): R=c>>11&31; G=c>>5&63; B=c&31; P.append((R<<3|R>>2,G<<2|G>>4,B<<3|B>>2))
        if c0>c1: P+=[tuple((2*P[0][i]+P[1][i])//3 for i in range(3)),tuple((P[0][i]+2*P[1][i])//3 for i in range(3))]
        else: P+=[tuple((P[0][i]+P[1][i])//2 for i in range(3)),(0,0,0)]
        bx=b%(W//4); by=b//(W//4)
        for j in range(16): p=((by*4+j//4)*W+bx*4+j%4)*3; o[p:p+3]=bytes(P[bits>>2*j&3])
    return bytes(o)
order=sys.argv[1] if len(sys.argv)>1 else '20,13'; bake=sys.argv[2] if len(sys.argv)>2 else 'D:/unpasm-source/Instances/w2/builds/snap_L6h2.mst'; base=sys.argv[3] if len(sys.argv)>3 else 'sc/h2/we06multi06/x.lmv'
M={int(r['obj']):r for r in csv.DictReader(open('sim/ov_mtx.csv')) if r['mesh']=='gom_ctytwr1'}
T=list(csv.DictReader(open('twr.csv'))); mats=[('temh_lit7',156,0,0),('temh_trm07',6,0,0),('temh_dr2',6,0,0),('temh_trm04',12,0,0),('temh_bldg01',171,0,15),('temh_panl01',114,0,0),('temh_beam01',24,0,0),('temh_bldg01',138,0,15)]
P={}
for l in open('sim/objx.csv'):
    f=l.split(',')
    if 'gom_ctytwr1' in f[1]: P.setdefault(int(f[1][3:6]),{})[tuple(sorted((round(float(f[2+3*i]),1),round(float(f[3+3*i]),1),round(float(f[4+3*i]),1)) for i in range(3)))]=float(f[11])
W=open('sim/walk.csv').read().splitlines(); n=int(W[-1].split(',')[0])+1; recs=[]; miss=0; ps=0; back=0
for t,ob in enumerate(int(x) for x in order.split(',')):
    m=M[ob]; g=lambda k:[float(m[k+a]) for a in 'xyz']; r,u,fr,p0=g('r'),g('u'),g('f'),[float(m['p'+a]) for a in 'xyz']
    for i in range(0,len(T),3):
        c=T[i:i+3]; pt=[];nn=[];uv=[]
        for v in c:
            x,y,z=float(v['x']),float(v['y']),float(v['z']); a,b,d=float(v['nx']),float(v['ny']),float(v['nz'])
            pt.append([r[k]*x+u[k]*y+fr[k]*z+p0[k] for k in range(3)]); nn.append([r[k]*a+u[k]*b+fr[k]*d for k in range(3)]); uv+=[float(v['u']),float(v['v'])]
        vs=frozenset(v['vert'] for v in c)
        if i==0: seen=set()
        if vs in seen: nn=[[-v for v in w] for w in nn]; back+=1
        seen.add(vs)
        key=tuple(sorted(tuple(round(q,1) for q in p) for p in pt)); mk=P[ob].get(key)
        if mk is None: miss+=1
        fl=64 if mk is not None and mk>0 else 0; ps+=fl>0
        W.append(','.join([str(n),str(5+t),str(i//3),'twr%d'%t,str(fl),'0','0']+['%.9g'%struct.unpack('<f',struct.pack('<f',q))[0] for p in pt for q in p]+['%.9g'%q for p in nn for q in p])); n+=1
        e1=[pt[1][k]-pt[0][k] for k in range(3)]; e2=[pt[2][k]-pt[0][k] for k in range(3)]; q=[e1[1]*e2[2]-e1[2]*e2[1],e1[2]*e2[0]-e1[0]*e2[2],e1[0]*e2[1]-e1[1]*e2[0]]; L=sum(v*v for v in q)**.5 or 1
        recs.append(struct.pack('<2H24f',4+t,4+t,*[v/L for v in q],*[v for p in pt for v in p],*uv,*uv))
print('tower triangles',len(recs),'not among the blockers',miss,'pass light',ps,'backs',back)
open('sim2/walk.csv','w').write('\n'.join(W)+'\n'); open('sim2/objx.csv','w').write(''.join(l for l in open('sim/objx.csv') if 'gom_ctytwr1' not in l))
b=gzip.open(base,'rb').read(); na,nb=struct.unpack_from('<2i',b,4); nt=struct.unpack_from('<i',b,12)[0]; o=16; pg=[]
for i in range(na+nb): w,h=struct.unpack_from('<2H',b,o); pg.append(b[o:o+4+w*h*3]); o+=4+w*h*3
R=rd('D:/unpasm-source/Original_Sources/retailxbox.mst'); B=rd(bake); hd=struct.pack('<2H',256,256)
A=pg[:na]+[hd+page(R,'0316multi06.tga'),hd+page(R,'0326multi06.tga')]; C=pg[na:]+[hd+page(B,'0316multi06.tga'),hd+page(B,'0326multi06.tga')]
def wr(p,x,y): gzip.open(p,'wb').write(b[:4]+struct.pack('<3i',na+2,nb+2,nt+len(recs))+b''.join(x)+b''.join(y)+b[o:]+b''.join(recs))
wr('sim2/w.lmv',A,C); wr('sim2/pasm.lmv',C,C); print('pages',na+2,'triangles',nt+len(recs))
