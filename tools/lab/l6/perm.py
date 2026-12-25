import struct,csv,collections,math
b=open('w/pix.bin','rb').read(); nm=struct.unpack_from('<i',b,0)[0]; o=4; pg=[]
for m in range(nm): w,h=struct.unpack_from('<2i',b,o); o+=8; pg.append(b[o:o+w*h*4]); o+=w*h*4
T=list(csv.DictReader(open('twr.csv'))); C=collections.OrderedDict()
for i in range(0,len(T),3): C.setdefault((int(T[i]['px']),int(T[i]['py'])),[]).append(i//3)
tg=[open('tga_h2/%s6multi06.tga'%n,'rb').read() for n in('031','032')]
def rast(tris):
    s=set()
    for k in tris:
        p=[(float(c['u'])*256,float(c['v'])*256) for c in T[3*k:3*k+3]]
        for y in range(int(min(a[1] for a in p)),int(max(a[1] for a in p))+1):
            for x in range(int(min(a[0] for a in p)),int(max(a[0] for a in p))+1):
                q=[(p[(i+1)%3][0]-p[i][0])*(y+.5-p[i][1])-(p[(i+1)%3][1]-p[i][1])*(x+.5-p[i][0]) for i in range(3)]
                if (all(v>=0 for v in q) or all(v<=0 for v in q)) and pg[4][(y*256+x)*4+3]==1: s.add((x,y))
    return s
R={c:rast(t) for c,t in C.items()}; big={c:(max(x for x,y in r)-c[0]+1,max(y for x,y in r)-c[1]+1) for c,r in R.items() if r}
def cost(c,s): # cluster c's light against pasm's page at slot s
    e=n=0
    for x,y in R[c]:
        X,Y=x-c[0]+s[0],y-c[1]+s[1]
        if X>255 or Y>255: return 1e9
        for j in (0,1):
            for k in range(3): d=pg[4+j][(y*256+x)*4+k]-tg[j][18+(Y*256+X)*4+2-k]; e+=min(d*d,900); n+=1
    return e/max(n,1)
dim={}
for c,t in C.items():
    u=[float(a['u'])*256 for k in t for a in T[3*k:3*k+3]]; v=[float(a['v'])*256 for k in t for a in T[3*k:3*k+3]]; dim[c]=(round(max(u)-min(u),1),round(max(v)-min(v),1))
print('charts',len(C)); bad=[c for c in C if R[c] and cost(c,c)>20]; print('bad',len(bad))
for c in bad:
    o=sorted((cost(c,s),s) for s in C if s!=c and abs(dim[s][0]-dim[c][0])<1.2 and abs(dim[s][1]-dim[c][1])<1.2)[:3]; print('chart',c,'tris',C[c][:6],len(C[c]),'size',dim[c],'own %.0f'%cost(c,c),'better in',[(round(e),s,C[s][:3]) for e,s in o])
