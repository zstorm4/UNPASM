# pages.py <master> : each of we06's pages against retail: bytes off, alpha / colour, blocks unlike
import sys,struct,re
def rd(p):
    f=open(p,'rb'); h=f.read(0x6C); n=struct.unpack_from('<8I',h,0)[3]; e=f.read(n*36); r={}
    for i in range(n):
        b=e[i*36:i*36+36]; w=struct.unpack('<5I',b[16:36]); r[b[:16].split(b'\0')[0].decode('latin1').lower()]=w
    return f,r
fa,ra=rd('D:/unpasm-source/Original_Sources/retailxbox.mst'); fb,rb=rd(sys.argv[1]); c=sys.argv[2] if len(sys.argv)>2 else '6multi06'
def g(f,w): f.seek(w[1]); return f.read(w[2])
T=0;N=0
for k in sorted(ra):
    if not re.match(r'^\d\d\d?6multi06\.tga$',k) : continue
    a=g(fa,ra[k]); k2=k[:3]+sys.argv[2][3:]+'.tga' if len(sys.argv)>2 else k
    if k2 not in rb: print(k,'missing',k2); continue
    b=g(fb,rb[k2]); hd=sum(x!=y for x,y in zip(a[:128],b[:128])); d=sum(x!=y for x,y in zip(a,b)); al=co=bl=0
    for o in range(128,len(a),16):
        if a[o:o+16]!=b[o:o+16]: bl+=1
        al+=sum(x!=y for x,y in zip(a[o:o+8],b[o:o+8])); co+=sum(x!=y for x,y in zip(a[o+8:o+16],b[o+8:o+16]))
    print(k,len(a),len(b),'header',hd,'off',d,'alpha',al,'colour',co,'blocks unlike',bl,'of',(len(a)-128)//16); T+=d; N+=d==0
print('equal',N,'bytes off',T)
