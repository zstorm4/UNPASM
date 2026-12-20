# pasm's lightmap post-process (LightMapTex.cpp): raw 8-bit texels (0 = empty) -> GrowData x9 -> BlurFilter 9-tap -> ApplyMinRGB
import numpy as np
def grow(d,iters=9):
    d=d.copy(); h,w,_=d.shape
    for it in range(iters):
        old=d.copy(); empty=(old.sum(2)==0)
        filled=~empty
        # order: left, right, up, down neighbour (first non-empty wins)
        newv=np.zeros_like(old); got=np.zeros((h,w),bool)
        for dx,dy in ((-1,0),(1,0),(0,-1),(0,1)):
            nb=np.zeros_like(old); nbf=np.zeros((h,w),bool)
            ys=slice(max(0,dy),h+min(0,dy)); yd=slice(max(0,-dy),h+min(0,-dy))
            xs=slice(max(0,dx),w+min(0,dx)); xd=slice(max(0,-dx),w+min(0,-dx))
            nb[yd,xd]=old[ys,xs]; nbf[yd,xd]=filled[ys,xs]
            take=empty&~got&nbf
            newv[take]=nb[take]; got|=take
        d[got]=newv[got]
    return d
def blur(d):
    h,w,_=d.shape; out=d.copy(); nz=(d.sum(2)>0)
    acc=np.zeros((h,w,3)); cnt=np.zeros((h,w))
    for dx in (-1,0,1):
        for dy in (-1,0,1):
            yy=np.clip(np.arange(h)+dy,0,h-1); xx=np.clip(np.arange(w)+dx,0,w-1)
            sub=d[yy][:,xx]; m=nz[yy][:,xx]
            acc+=sub*m[:,:,None]; cnt+=m
    # pasm: sum then *fTapMult (float 1/n), truncate
    mult=np.array([0]+[np.float32(1.0)/np.float32(n) for n in range(1,10)],np.float32)
    av=(acc.astype(np.float32)*mult[cnt.astype(int)][:,:,None]).astype(np.uint8)
    out[nz]=av[nz]
    return out
def post(raw,floor=(20,20,20)):
    d=grow(raw.astype(np.int64)); d=blur(d)
    return np.maximum(d,np.array(floor))
