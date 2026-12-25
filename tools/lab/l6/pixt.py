import struct,collections,sys
b=open('w/pix.bin','rb').read(); nm=struct.unpack_from('<i',b,0)[0]; o=4; names=['001','002','003','004','031','032']
for m in range(nm):
    w,h=struct.unpack_from('<2i',b,o); o+=8; t=open('tga_h2/%s6multi06.tga'%names[m],'rb').read(); d=collections.Counter(); ex=[]
    for y in range(h):
        for x in range(w):
            k=(y*w+x)*4; q=b[o+k:o+k+4]; z=t[18+k:18+k+4]
            if q[3]==0: d['none ok' if tuple(z[:3])==(20,20,20) else 'none BAD']+=1; continue
            dv=[q[c]-z[2-c] for c in range(3)]; df=max(map(abs,dv)); d[(q[3],min(df,5))]+=1
            if df>1 and q[3]==1: ex.append((df,x,y,tuple(q[:3]),(z[2],z[1],z[0])))
    o+=w*h*4
    if m>3: print(names[m],sorted(d.items(),key=str)); ex.sort(reverse=True); print('   ',ex[:12],len(ex))
