import struct,csv,collections
b=open('w/pix.bin','rb').read(); nm=struct.unpack_from('<i',b,0)[0]; o=4; pg=[]
for m in range(nm): w,h=struct.unpack_from('<2i',b,o); o+=8; pg.append((w,h,b[o:o+w*h*4])); o+=w*h*4
W=[r for r in csv.DictReader(open('sim2/walk.csv')) if r['seg']=='5']; T=list(csv.DictReader(open('twr.csv')))
# source material of each source triangle by vertex numbers
names=[('lit7a',156),('trm07',6),('dr2',6),('trm04',12),('bldg01a',171),('panl01a',114),('beam01',24),('bldg01b',138),('bldg01c',360),('bldg02a',66),('bldg02b',21),('panl01b',258),('lit7b',21),('lit7c',21),('ctygd00*2',30),('grph02 sh1',12),('jlo sh1',6),('ants01*2 sh1',36),('trm02',48),('grill*2 sh1',6),('xwal02',24),('trm02b',6),('jlo sh2',12)]
import subprocess
V=collections.Counter()
def inside(u,v,p):
    s=[]
    for i in range(3): x1,y1=p[i]; x2,y2=p[(i+1)%3]; s.append((x2-x1)*(v-y1)-(y2-y1)*(u-x1))
    return all(q>=-1e-9 for q in s) or all(q<=1e-9 for q in s)
t=open('tga_h2/0316multi06.tga','rb').read(); w,h,q=pg[4]; bad=collections.Counter(); tot=collections.Counter(); info={}
tr=[[(float(c['u'])*256,float(c['v'])*256) for c in T[i:i+3]] for i in range(0,len(T),3)]
for k,p in enumerate(tr):
    x0,x1=int(min(a for a,_ in p)),int(max(a for a,_ in p))+1; y0,y1=int(min(a for _,a in p)),int(max(a for _,a in p))+1
    for y in range(y0,y1+1):
        for x in range(x0,x1+1):
            if x<256 and y<256 and inside(x+.5,y+.5,p):
                j=(y*256+x)*4; d=max(abs(q[j+c]-t[18+j+2-c]) for c in range(3)); tot[k]+=1
                if d>4: bad[k]+=1; info.setdefault(k,(x,y,tuple(q[j:j+3]),(t[18+j+2],t[18+j+1],t[18+j])))
print(sum(bad.values()),'bad texels in',len(bad),'triangles')
for k,n in sorted(bad.items(),key=lambda z:-z[1])[:46]:
    r=W[k]; print(k,'%d/%d'%(n,tot[k]),'fl',r['flags'],'P0 %s %s %s'%(r['x0'],r['y0'],r['z0']),'n %.2f %.2f %.2f'%tuple(float(r[c+'0']) for c in('nx','ny','nz')),'sim %s pasm %s'%info[k][2:], 'vert',T[3*k]['vert'])
