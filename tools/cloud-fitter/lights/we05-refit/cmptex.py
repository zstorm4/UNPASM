# cmptex.py <bake dir> <pasm tga dir>: texels that differ (uncompressed), per page
import sys
d,t=sys.argv[1:3]
pages={1:('0005',256,128),3:('0025',1024,512),4:('0035',1024,1024),5:('0045',1024,1024)}
for p,(nm,w,h) in pages.items():
    b=open(f'{d}/{p}.bgra','rb').read(); q=open(f'{t}/{nm}multi05.tga','rb').read()[18:]
    L=[]
    for y in range(h):
        for x in range(w):
            i=y*4096+x*4; j=(y*w+x)*4
            if b[i:i+3]!=q[j:j+3]: L.append((x,y,tuple(b[i+2::-1][:3]) if False else (b[i+2],b[i+1],b[i]),(q[j+2],q[j+1],q[j])))
    mx=max([max(abs(a-c) for a,c in zip(o,r)) for _,_,o,r in L] or [0])
    print(nm,len(L),'max',mx); [print('  ',l) for l in L if max(abs(a-c) for a,c in zip(l[2],l[3]))>=1]
