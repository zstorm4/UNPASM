# oracle.py: pasm's own DXT3 compressor through 16 slot textures (zz{a-d}{0016..0046}) in Local/LightMaps/we06multi06
import numpy as np, struct, subprocess, os, time
SLOT='/home/user/pasm/PasmFolders/Local/LightMaps/zzoracle'
MST='/home/user/pasm/PasmFolders/Master/mettlearms_xb.mst'
T='/home/user/build/lmtools-tune/bin/Release/net8.0/lmtools'
MAPN=['0016','0026','0036','0046']
FOOT=b'\x00'*8+b'TRUEVISION-XFILE.\x00'
def write_tga(path,img):
    h,w,_=img.shape
    hdr=bytes([0,0,2,0,0,0,0,0,0,0,0,0])+struct.pack('<HH',w,h)+bytes([32,32])
    px=np.zeros((h,w,4),np.uint8); px[:,:,0]=img[:,:,2]; px[:,:,1]=img[:,:,1]; px[:,:,2]=img[:,:,0]; px[:,:,3]=255
    open(path,'wb').write(hdr+px.tobytes()+FOOT)
def e565(c):
    r=(c>>11)&31; g=(c>>5)&63; b=c&31
    return np.array([(r<<3)|(r>>2),(g<<2)|(g>>4),(b<<3)|(b>>2)],np.int64)
def decode(data,w,h):
    d=data[128:]; img=np.zeros((h,w,3),np.int64); k=0
    for by in range(0,h,4):
        for bx in range(0,w,4):
            c0,c1,idx=struct.unpack_from('<HHI',d,k*16+8); k+=1
            p0=e565(c0);p1=e565(c1)
            pal=[p0,p1,(2*p0+p1)//3,(p0+2*p1)//3] if c0>c1 else [p0,p1,(p0+p1)//2,np.zeros(3,np.int64)]
            for i in range(16): img[by+i//4,bx+i%4]=pal[(idx>>(2*i))&3]
    return img
def compress(sets):
    """sets: list of up to 4 lists of 4 uint8 RGB arrays (maps 0016..0046). Returns decoded arrays."""
    letters='abcd'
    for si,maps in enumerate(sets):
        for mi,img in enumerate(maps): write_tga(f'{SLOT}/zz{letters[si]}{MAPN[mi]}.tga',np.clip(img,0,255).astype(np.uint8))
    env=dict(os.environ,DISPLAY=':5')
    subprocess.run(['/home/user/pasm/zzsel.sh'],env=env,check=True)
    if os.path.exists(MST): os.remove(MST)
    subprocess.run(['xdotool','mousemove','847','664','click','1'],env=env,check=True)
    for i in range(600):
        if os.path.exists(MST): break
        time.sleep(0.5)
    s=None
    for i in range(60):
        time.sleep(1); n=(os.path.getsize(MST),os.path.getmtime(MST))
        if n==s: break
        s=n
    out=[]
    for si,maps in enumerate(sets):
        row=[]
        for mi,img in enumerate(maps):
            p='/tmp/zz.bin'; subprocess.run([T,'dxtraw',MST,f'zz{letters[si]}{MAPN[mi]}.tga',p],env=dict(env,UNPASM_LOCAL='-'),check=True,stdout=subprocess.DEVNULL)
            row.append(decode(open(p,'rb').read(),img.shape[1],img.shape[0]))
        out.append(row)
    return out
