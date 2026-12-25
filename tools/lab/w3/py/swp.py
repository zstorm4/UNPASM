# swp.py <in> <world> <kind> <out> a:b,... : items a and b change places
import sys; w=sys.argv[2]; import subprocess,sys as s
import struct; s.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
n=wldsrc.load(s.argv[1]+'/'+w+'.wld')[0].mats[int(s.argv[3])].num//3; o=list(range(n))
for p in s.argv[5].split(','): a,b=map(int,p.split(':')); o[a],o[b]=o[b],o[a]
open('x/swp.o','w').write('\n'.join('%d\t0'%i for i in o)); subprocess.run([s.executable,'-I','py/putord.py',s.argv[1],w,s.argv[3],'x/swp.o',s.argv[4]],check=True)
