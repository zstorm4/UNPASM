import struct,collections,csv,sys
b=open('w/pix.bin','rb').read(); nm=struct.unpack_from('<i',b,0)[0]; o=4
R={(int(r['map']),int(r['x']),int(r['y'])):r for r in csv.DictReader(open('w/u1.csv')) if r['map']!='-1'}
for m in range(nm):
    w,h=struct.unpack_from('<2i',b,o); o+=8; t=open(sys.argv[2]%(m+1),'rb').read(); d=collections.Counter(); ex=[]
    for y in range(h):
        for x in range(w):
            k=(y*w+x)*4; q=b[o+k:o+k+4]; z=t[18+k:18+k+4]
            if q[3]==0: d['none ok' if tuple(z[:3])==(20,20,20) else 'none BAD']+=1; continue
            df=max(abs(q[c]-z[2-c]) for c in range(3)); d[(q[3],min(df,9))]+=1
            if df>1 and q[3]==1: ex.append((df,x,y,tuple(q[:3]),(z[2],z[1],z[0])))
    o+=w*h*4; print(m,w,h,sorted(d.items(),key=str)); ex.sort(reverse=True)
    for e in ex[:int(sys.argv[1]) if len(sys.argv)>1 else 8]: r=R.get((m,e[1],e[2])); print('   ',e,r and (r['px'],r['py'],r['pz'],r['ny']))
