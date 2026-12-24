# kcheck.py <cand data file>: only lamp lines differ from the current data file (count, all # lines incl. sha256, LF, line count);
# the 42 strictfreeze lamps, lmshoot and lmshoot5 are byte-identical; list the changes
import sys,numpy as np
A=open('/home/user/src/data/Worlds/we02multi02.txt','rb').read(); B=open(sys.argv[1],'rb').read()
assert b'\r' not in B and A.endswith(b'\n')==B.endswith(b'\n')
la=A.split(b'\n'); lb=B.split(b'\n'); assert len(la)==len(lb)
fr=set(open('/home/user/work/we02/swarm/lampN/strictfreeze.txt').read().strip().split(','))|{'lmshoot','lmshoot5'}
ch=[];bad=[]
for a,b in zip(la,lb):
    if a==b: continue
    assert not a.startswith(b'#') and not b.startswith(b'#'), 'a # line differs'
    fa=a.decode().split(' '); fb=b.decode().split(' '); assert fa[0]==fb[0] and fa[1]==fb[1] and len(fa)==len(fb) and fa[5:8]==fb[5:8] and fa[13:]==fb[13:]
    if fa[0] in fr: bad.append(fa[0])
    pa=np.array(fa[2:5],float); pb=np.array(fb[2:5],float); ca=np.array(fa[9:12],float)*float(fa[12]); cb=np.array(fb[9:12],float)*float(fb[12])
    ch.append((fa[0],np.linalg.norm(pb-pa),float(fb[8])/float(fa[8]),cb/np.maximum(ca,1e-9)))
print('%d lamp lines changed; all # lines (sha256 included), line count, LF identical; frozen lamps changed: %s'%(len(ch),bad or 'none'))
for n,d,r,s in ch: print('  %-10s moved %.3f radius x%.3f colour x %.2f/%.2f/%.2f'%(n,d,r,*s))
sys.exit(1 if bad else 0)
