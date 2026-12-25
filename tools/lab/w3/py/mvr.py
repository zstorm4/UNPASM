# mvr.py <in> <world> <kind> <out> <a> <n> <before>: a run of n items from a put before item <before>
import sys,subprocess; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,k,out=sys.argv[1:5]; a,n,b=map(int,sys.argv[5:8]); N=wldsrc.load(d+'/'+w+'.wld')[0].mats[int(k)].num//3; o=list(range(N)); r=o[a:a+n]; o=o[:a]+o[a+n:]; p=o.index(b) if b in o else len(o); o=o[:p]+r+o[p:]
open('x/mvr.o','w').write('\n'.join('%d\t0'%i for i in o)); subprocess.run([sys.executable,'-I','py/putord.py',d,w,k,'x/mvr.o',out],check=True)
