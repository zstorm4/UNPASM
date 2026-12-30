# retpages.py <folder of `lmtools raw <mst> <folder> tga`> <world, e.g. we05multi05> <scene.bin> <out folder>
# Retail's stored pages laid out 1024 x 1024 for the solver: <out>/<page>.raw, header 'PAGE' width height, then DXT3 blocks.
# A world's pages are paired with the scene's volumes in order, by size: some volumes have none, and placed objects can have pages of their own.
import sys,struct,glob,os
d,w,scene,out=sys.argv[1:5]; os.makedirs(out,exist_ok=True)
f=open(scene,'rb'); nt,nc,nch=struct.unpack('<3i',f.read(12)); P={}
for k in range(nch):
    b=f.read(60); p,pw,ph=struct.unpack('<3i',b[:12]); P[p]=(pw,ph)
if os.path.exists(scene+'.obj'):          # the placed objects' own pages, from lmobjpages
    b=open(scene+'.obj','rb').read(); o=4
    for k in range(struct.unpack_from('<i',b,0)[0]):
        p,pw,ph,l,nc,nt=struct.unpack_from('<3if2i',b,o); o+=24+48+nc*44+nt*76; P[p]=(pw,ph)
tag=w[3:]; F=[]          # we05multi05 -> pages 000..NNN + 5multi05
for fn in sorted(glob.glob(os.path.join(d,'**','[0-9][0-9][0-9]'+tag+'.tga'),recursive=True)): F.append((int(os.path.basename(fn)[:3]),struct.unpack('<HH',open(fn,'rb').read(32)[28:32]),fn))
K=sorted(P); n,m=len(K),len(F); T=[[0]*(m+1) for _ in range(n+1)]
same=n==m and all(P[k][0]==q[1][0] for k,q in zip(K,F))          # as many of each: in order, whatever the heights say (a page can be taller than its charts need)
g=lambda i,j: (10**6 if i==j else -10**9) if same else (1000+(K[i]==F[j][0])) if P[K[i]]==F[j][1] else -10**9
for i in range(n-1,-1,-1):
    for j in range(m-1,-1,-1): T[i][j]=max(T[i+1][j],T[i][j+1],g(i,j)+T[i+1][j+1])
i=j=0; got=0
while i<n and j<m:
    if T[i][j]==g(i,j)+T[i+1][j+1]:
        p=K[i]; pw,ph=F[j][1]; b=open(F[j][2],'rb').read()[128:128+pw*ph]; assert len(b)==pw*ph; o=bytearray(1024*1024)
        for y in range(ph//4): o[y*4096:y*4096+pw*4]=b[y*pw*4:(y+1)*pw*4]
        open(os.path.join(out,'%d.raw'%p),'wb').write(struct.pack('<4s2i',b'PAGE',pw,ph).ljust(128,b'\0')+o); print('page',p,os.path.basename(F[j][2]),pw,'x',ph); i+=1; j+=1; got+=1
    elif T[i][j]==T[i+1][j]: print('volume',K[i],P[K[i]],'has no page'); i+=1
    else: print('page',F[j][0],F[j][1],'has no volume'); j+=1
for q in range(i,n): print('volume',K[q],P[K[q]],'has no page')
for q in range(j,m): print('page',F[q][0],F[q][1],'has no volume')
