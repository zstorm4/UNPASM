import sys; sys.path.insert(0,'.'); import lmdiff
R='D:/unpasm-source/Original_Sources/retailxbox.mst'; L='D:/unpasm-source/Output/inv/q2/snap_r11_done.mst'; H='snaps/h1a.mst'
E={n:lmdiff.rd(p)[0]('tesh_wind02.tga') for n,p in (('retail',R),('live',L),('h1a',H))}
b=E['retail']; print('fmt/lods',b[:0x40].hex()); 
off=128; n=len(b)-128
def cls(i): return 'header' if i<128 else ('alpha' if (i-128)%16<8 else 'colour')
import collections
for x,y in (('live','h1a'),('live','retail'),('h1a','retail')):
    d=[i for i in range(len(b)) if E[x][i]!=E[y][i]]; print(x,y,len(d),collections.Counter(cls(i) for i in d))
