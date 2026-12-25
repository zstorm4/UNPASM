# tools_cmp.py <bake dir of N.bgra (1024 wide)> : crop, compress with dxt32f, compare with r1-c's stored pages, retail's, and pasm's r1-c uncompressed tga
import sys,os,subprocess,struct
d=sys.argv[1]; A='/home/user/work/we05m/agentB'
pages={1:('0005',256,128),3:('0025',1024,512),4:('0035',1024,1024),5:('0045',1024,1024)}
tot={'r1c':0,'ret':0,'r1c_eq':0,'ret_eq':0}
for p,(nm,w,h) in pages.items():
    b=open(f'{d}/{p}.bgra','rb').read(); c=b''.join(b[y*4096:y*4096+w*4] for y in range(h))
    open(f'{d}/{p}.crop','wb').write(c)
    subprocess.run([A+'/sim/dxt32f',A+'/pasm/pasm.exe',str(w),str(h),f'{d}/{p}.crop',f'{d}/{p}.dxt'],check=True)
    o=open(f'{d}/{p}.dxt','rb').read()
    t=open(f'/home/user/pasm/bakes/we05multi05/r1-c/tga/{nm}multi05.tga','rb').read()[18:18+w*h*4]
    tx=sum(1 for i in range(0,len(c),4) if c[i:i+3]!=t[i:i+3])
    for k,f in (('r1c',f'{A}/r1c_raw/{nm}multi05.tga'),('ret',f'{A}/rawtga/{nm}multi05.tga')):
        s=open(f,'rb').read()[128:]; n=sum(x!=y for x,y in zip(o,s)); tot[k]+=n; tot[k+'_eq']+=(o==s)
        print(p,nm,k,'bytes off',n, 'equal' if o==s else '')
    print(p,nm,'texels differing from pasm r1-c tga:',tx)
print(tot)
