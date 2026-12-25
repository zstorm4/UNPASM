# kmv.py <in> <world> <out> <kind>:<before kind> ...: kinds put elsewhere in the file's order
import sys,os,shutil; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,out=sys.argv[1:4]; s=wldsrc.load(d+'/'+w+'.wld')[0]; f=bytearray(open(d+'/'+w+'.wld','rb').read()); o=list(range(len(s.mats)))
for a in sys.argv[4:]: k,b=map(int,a.split(':')); o.remove(k); o.insert(o.index(b) if b in o else len(o),k)
R=[bytes(f[t.off:t.off+1692]) for t in s.mats]
for p,k in enumerate(o): f[s.mats[p].off:s.mats[p].off+1692]=R[k]
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out)
