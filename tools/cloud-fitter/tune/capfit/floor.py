import numpy as np,collections
from load13 import lmvload
from PIL import Image
BK='/home/user/pasm/bakes/we06multi06/r33-c/'
A,Bt,T=lmvload(BK+'we06multi06.lmv')
U=[np.array(Image.open(BK+'tga/%s6multi06.tga'%n).convert('RGB')).astype(int) for n in ('001','002','003','004')]
cr=collections.Counter(); co=collections.Counter(); pair=collections.Counter()
for m in range(4):
    h,w,_=A[m].shape
    for y in range(0,h,4):
        for x in range(0,w,4):
            u=U[m][y:y+4,x:x+4]
            if (u==20).all():
                cr[tuple(A[m][y:y+4,x:x+4].reshape(-1,3).astype(int).mean(0).round(1))]+=1; co[tuple(Bt[m][y:y+4,x:x+4].reshape(-1,3).astype(int).mean(0).round(1))]+=1
print('blocks where our uncompressed is all floor 20: retail decoded block means',cr.most_common(8)); print('ours decoded',co.most_common(4))
# retail texel values in dark areas
v=np.concatenate([A[m].reshape(-1,3) for m in range(4)]).astype(int)
print('retail darkest values per channel', [sorted(collections.Counter(v[:,c]).items())[:6] for c in range(3)])
v=np.concatenate([Bt[m].reshape(-1,3) for m in range(4)]).astype(int)
print('ours darkest values per channel', [sorted(collections.Counter(v[:,c]).items())[:6] for c in range(3)])
