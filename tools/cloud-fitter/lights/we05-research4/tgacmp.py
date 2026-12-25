import sys, numpy as np, os
def rd(p):
    b=open(p,'rb').read(); w=b[12]|b[13]<<8; h=b[14]|b[15]<<8; bpp=b[16]
    a=np.frombuffer(b,dtype=np.uint8,offset=18+b[0],count=w*h*(bpp//8)).reshape(h,w,bpp//8)
    return a
A,B=sys.argv[1],sys.argv[2]
for n in sorted(os.listdir(A)):
    if not n.endswith('.tga'): continue
    a=rd(os.path.join(A,n)).astype(int); b=rd(os.path.join(B,n)).astype(int)
    # BGRA
    used=(a[...,3]>0)|(a[...,:3].sum(-1)>0)
    d=b[...,:3]-a[...,:3]
    print(n, a.shape, 'px differing', int((d!=0).any(-1).sum()), 'of', a.shape[0]*a.shape[1])
    for ch,nm in ((2,'R'),(1,'G'),(0,'B')):
        av=a[...,ch]; bv=b[...,ch]
        print('  %s ret min %d c0 min %d | ret hist low %s | c0 hist low %s' % (nm, av.min(), bv.min(),
              np.bincount(av.ravel(),minlength=256)[:30].tolist(), np.bincount(bv.ravel(),minlength=256)[:30].tolist()))
