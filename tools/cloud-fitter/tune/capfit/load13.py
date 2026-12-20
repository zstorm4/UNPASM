import sys,math,numpy as np,gzip,struct
sys.path.insert(0,'/home/user/work/we06/swarm/agent8')
from load import load as lmvload, B, taps, samp
def tga(p):
    d=open(p,'rb').read(); idl=d[0]; w,h=struct.unpack_from('<HH',d,12); bpp=d[16]; desc=d[17]
    o=18+idl; n=w*h*(bpp//8); px=np.frombuffer(d[o:o+n],np.uint8).reshape(h,w,bpp//8)[:,:,:3][:,:,::-1].astype(float)
    if not (desc&0x20): px=px[::-1]
    return px,(d[2],bpp,desc)
