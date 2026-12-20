import sys,numpy as np
from load13 import *
from PIL import Image
BK='/home/user/pasm/bakes/we06multi06/r33-c/'
A,Bt,T=lmvload(BK+'we06multi06.lmv')
m,y,x,r=map(int,sys.argv[1:5]); ch=int(sys.argv[5]) if len(sys.argv)>5 else -1
U=np.array(Image.open(BK+'tga/%s6multi06.tga'%['001','002','003','004'][m]).convert('RGB')).astype(int)
for lab,M in (('retail',A[m]),('ours unc',U),('ours dec',Bt[m])):
    print(lab, 'rows %d-%d cols %d-%d'%(y-r,y+r,x-r,x+r))
    for yy in range(y-r,y+r+1):
        print(' '.join(('%3d'%M[yy,xx].mean() if ch<0 else '%3d'%M[yy,xx,ch]) for xx in range(x-r,x+r+1)))
