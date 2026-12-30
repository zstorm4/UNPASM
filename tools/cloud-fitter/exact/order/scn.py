import struct,numpy as np
def load(p):
    b=open(p,'rb').read(); nt,nc,nch=struct.unpack('<3i',b[:12]); h=b[:12+60*nch]; r=np.frombuffer(b,dtype=np.dtype([('p','<f4',9),('n','<f4',9),('e','<i4',3),('vol','<i4'),('chart','<i4'),('ray','<i4'),('thru','<f4'),('obj','<i4')]),offset=len(h),count=nt); return h,nc,r
