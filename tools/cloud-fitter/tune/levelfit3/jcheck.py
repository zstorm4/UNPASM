# jcheck.py <cand data file> : only lamp lines differ from the current data file (count, # lines, LF, line count), list the changes,
# and the placed-object check: no changed lamp's old or new sphere reaches within 3 units of a placed object (gom_jpad00 x2)
import sys,numpy as np
A=open('/home/user/src/data/Worlds/we02multi02.txt','rb').read(); B=open(sys.argv[1],'rb').read()
assert b'\r' not in B and A.endswith(b'\n')==B.endswith(b'\n')
la=A.split(b'\n'); lb=B.split(b'\n'); assert len(la)==len(lb)
PADS=np.array([(-31.5,-7.6,78.2),(-226.8,-2.4,-17.3)]); ch=[]; worst=1e9
for a,b in zip(la,lb):
    if a==b: continue
    assert not a.startswith(b'#') and not b.startswith(b'#')
    fa=a.decode().split(' '); fb=b.decode().split(' '); assert fa[0]==fb[0] and fa[1]==fb[1] and len(fa)==len(fb) and fa[5:8]==fb[5:8] and fa[13:]==fb[13:]
    pa=np.array(fa[2:5],float); pb=np.array(fb[2:5],float); ra=float(fa[8]); rb=float(fb[8])
    m=min((np.linalg.norm(PADS-pa,axis=1)-ra).min(),(np.linalg.norm(PADS-pb,axis=1)-rb).min()); worst=min(worst,m)
    ca=np.array(fa[9:12],float)*float(fa[12]); cb=np.array(fb[9:12],float)*float(fb[12])
    ch.append((fa[0],np.linalg.norm(pb-pa),rb/ra,cb/np.maximum(ca,1e-9),m))
print(len(ch),'lamp lines changed; all other lines identical; closest changed-lamp sphere to a placed object: %.1f units beyond its radius'%worst)
print("(radius sphere margin is not the reach: pasm direct light reaches 5.7 x radius; see the pad check in jverify)")
for n,d,r,s,m in sorted(ch,key=lambda c:c[4]): print('  %-10s moved %.2f radius x%.3f colour x %.2f/%.2f/%.2f object margin %.1f'%(n,d,r,*s,m))
