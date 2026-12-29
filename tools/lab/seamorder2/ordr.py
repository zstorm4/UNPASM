# ordr.py: orders as lists of base ids; seam wishes, hard collision pairs, the 3 s list check of an order
import sys,re,json,os,subprocess,shutil,collections,itertools
H='D:/unpasm-source/Output/meshwork/L14c/ord/'; sys.path.insert(0,H); import col, numpy as np
from concurrent.futures import ThreadPoolExecutor
BF=H+'base/we14multi14.txt'; W='we14multi14'; X='D:/unpasm-source/Original_Sources/retailxbox.mst'; LT='D:/unpasm-source/Output/meshwork/LC/lt/lmtools.exe'

raw=[z for l in open(BF,encoding='latin1') if l.startswith('#! walk tris ') for t in l.split()[3:] for z in col.openrun(t)]
C=np.array(col.cons()); P0=col.pos(BF); s=P0[C[:,0]]<P0[C[:,1]]
SAFE=set()		# (pairs of triangles found free to swap in the world at hand, by their numbers: left out here)
HARD=[tuple(c) for c in C[s].tolist() if tuple(c) not in SAFE]
def order(f): P=col.pos(f); return np.argsort(P).tolist()
def pos(O): p=[0]*len(O); [p.__setitem__(b,i) for i,b in enumerate(O)]; return p
HA=np.array(HARD)
def broken(O): p=np.array(pos(O)); return HA[p[HA[:,0]]>p[HA[:,1]]].tolist()
def close(I):
    out=[]
    for x in I:
        m=re.match(r'(\d+\.\d+)\.(\d+)([a-z])$',x)
        if m and out and isinstance(out[-1],list) and out[-1][0]==m[1] and out[-1][3]==m[3] and out[-1][1]+out[-1][2]==int(m[2]): out[-1][2]+=1
        else: out.append([m[1],int(m[2]),1,m[3]] if m else x)
    return [x if isinstance(x,str) else '%s.%d%s'%(x[0],x[1],x[3])+('+%d'%x[2] if x[2]>1 else '') for x in out]
def write(O,f,src=H+'../live_src/data/we14multi14.txt'):
    b=open(src,'rb').read(); nl=b'\r\n' if b'\r\n' in b else b'\n'; L=b.decode('latin1').split(nl.decode()); k=0; q=0
    K=[]; 
    for i,l in enumerate(L):
        if l.startswith('#! walk tris '):
            n=sum(1 for x in col.BK if x==k); I=O[q:q+n]; assert all(col.BK[x]==k for x in I); L[i]='#! walk tris '+' '.join(close([raw[x] for x in I])); q+=n; k+=1
    open(f,'wb').write(nl.join(l.encode('latin1') for l in L))
cnt=itertools.count()
def lists(O):
    d=H+'v/o%d'%(next(cnt)%14); shutil.rmtree(d,ignore_errors=True); os.makedirs(d+'/ws'); write(O,d+'/'+W+'.txt'); e=dict(os.environ,UNPASM_STORE=d,UNPASM_LOCAL='-'); subprocess.run(['D:/unpasm-source/Code/unpasm/lmtools.exe','worlds',X,d+'/src',W,'--recover'],env=e,capture_output=True)
    for q,_,fs in os.walk(d+'/src'):
        for f in fs:
            if f in (W+'.wld',W+'.aid'): shutil.move(q+'/'+f,d+'/'+f)
    
    try: o=subprocess.run([LT,'walklists',X,d,d+'/ws',W],env=e,capture_output=True,text=True,timeout=60).stdout
    except subprocess.TimeoutExpired: return (0,0)
    m=re.search(r'(\d+) lists: (\d+) drawn as retail.s, (\d+) of',o); return (int(m[2]),int(m[3])) if m else (0,0)
def wishes():
    # seam pairs of every stage in base ids: (first, second) -> bytes
    Q={}
    for sf,tf,df in (('w/seams.txt','w/tris.txt',BF),('w/seamsb.txt','w/trisb.txt','dat/s1.txt'),('w/seamsc.txt','w/trisc.txt','dat/s2.txt'),('w/seamsd.txt','w/trisd.txt','dat/s3.txt'),('w/seamse.txt','w/trise.txt','dat/s4.txt')):
        dd={BF:'ord/base','dat/s1.txt':'ord/b','dat/s2.txt':'ord/c','dat/s3.txt':'ord/d','dat/s4.txt':'ord/e'}[df]; subprocess.run(['py','ord/smap.py',sf,tf,dd],capture_output=True); O=order(df)
        for g,x,y,k,a,b in json.load(open('ord/pairs.json')):
            if x and y and x[0]!=y[0]: Q[(O[y[0]],O[x[0]])]=g   # y wanted before x; a later stage's word wins
            if x and y and (O[x[0]],O[y[0]]) in Q and x[0]!=y[0]: del Q[(O[x[0]],O[y[0]])]
    return Q
