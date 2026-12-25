import csv,sys,zlib,struct
def png(fn,w,h,px):
    raw=b''.join(b'\0'+bytes(px[y*w*3:(y+1)*w*3]) for y in range(h)); c=lambda t,d: struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
    open(fn,'wb').write(b'\x89PNG\r\n\x1a\n'+c(b'IHDR',struct.pack('>2I5B',w,h,8,2,0,0,0))+c(b'IDAT',zlib.compress(raw))+c(b'IEND',b''))
R=list(csv.DictReader(open(sys.argv[1]))); out=sys.argv[2]; gain=float(sys.argv[3]) if len(sys.argv)>3 else 3
# three panels: retail, ours, missing (G centre grey 60) ; floors only
F=[r for r in R if float(r['ny'])>.8 and -140<float(r['py'])<-60]
x0=min(float(r['px']) for r in F); x1=max(float(r['px']) for r in F); z0=min(float(r['pz']) for r in F); z1=max(float(r['pz']) for r in F); s=1.0
print(x0,x1,z0,z1,len(F)); W=int((x1-x0)*s)+12; H=int((z1-z0)*s)+12; px=bytearray(W*3*H*3)
def box(cx,cy,col):
    for y in range(cy-4,cy+5):
        for x in range(cx-4,cx+5):
            if 0<=y<H and 0<=x<W*3: px[(y*W*3+x)*3:(y*W*3+x)*3+3]=bytes(col)
for r in F:
    X=int((float(r['px'])-x0)*s)+5; Y=int((float(r['pz'])-z0)*s)+5
    a=[int(r['r'+c]) for c in 'RGB']; o=[int(r['o'+c]) for c in 'RGB']
    for y in range(Y-4,Y+5):
        for x in range(X-4,X+5):
            if 0<=y<H and 0<=x<W:
                for k,c in enumerate((a,o,[max(0,min(255,int((a[q]-o[q])*gain)+0)) for q in range(3)])): i=(y*W*3+x+k*W)*3; px[i:i+3]=bytes(c)
png(out,W*3,H,px)
