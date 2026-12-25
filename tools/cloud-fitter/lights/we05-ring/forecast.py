# forecast.py <lights> [aid]: whole-page forecast like lmbytes (colour halves of every block; alpha matches retail in pasm's bakes): bytes off and pages equal
import sys,subprocess,os,tempfile
A='/home/user/work/we05m/agentD'; lst=sys.argv[1]; aid=sys.argv[2] if len(sys.argv)>2 else A+'/base/we05multi05.aid'
d=tempfile.mkdtemp(dir=A+'/shm')
subprocess.run([A+'/sim/bake',A+'/scene.bin',lst,aid,d],check=True,capture_output=True)
pages={1:('0005',256,128),3:('0025',1024,512),4:('0035',1024,1024),5:('0045',1024,1024)}
tot=0;eq=0;per=[]
for p,(nm,w,h) in pages.items():
    b=open(f'{d}/{p}.bgra','rb').read(); c=b''.join(b[y*4096:y*4096+w*4] for y in range(h)); open(f'{d}/{p}.crop','wb').write(c)
    subprocess.run([A+'/sim/dxt32f',A+'/pasm/pasm.exe',str(w),str(h),f'{d}/{p}.crop',f'{d}/{p}.dxt'],check=True)
    o=open(f'{d}/{p}.dxt','rb').read(); s=open(f'{A}/rawtga/{nm}multi05.tga','rb').read()[128:]
    n=sum(sum(o[i+k]!=s[i+k] for k in range(8,16)) for i in range(0,len(o),16)); tot+=n; eq+=n==0; per.append('%s:%d'%(nm,n))
for f in os.listdir(d): os.remove(os.path.join(d,f))
os.rmdir(d)
print(os.path.basename(lst),'forecast bytes off',tot,'pages equal %d of 4'%eq,' '.join(per))
