# japply.py <sol> <in data file> <out data file> [N|lamp,lamp,...] : apply a solution's lamp changes (top N by gain, or the named lamps, or all).
# Only the changed lamps' lines are rewritten; every other byte stays the same.
import sys,pickle,numpy as np
Z=pickle.load(open(sys.argv[1],'rb')); x=Z['x']; labels=Z['labels']
src=open(sys.argv[2],'rb').read(); lines=src.split(b'\n')
sel=None
if len(sys.argv)>4:
    a=sys.argv[4]
    sel=set(Z['rank'][:int(a)]) if a.isdigit() else set(a.split(','))
par={}
for k,l in enumerate(labels):
    if sel is not None and l[0] not in sel: continue
    par.setdefault(l[0],{})[(l[1],l[2])]=x[k]
def fmt(v,d): s=('%.'+str(d)+'f')%v; s=s.rstrip('0').rstrip('.') if '.' in s else s; return '0' if s in ('-0','') else s
n=0
for i,L in enumerate(lines):
    if L.startswith(b'#') or not L.strip(): continue
    f=L.decode('latin1').split(' ')
    if f[0] not in par: continue
    p=par[f[0]]
    if all(abs(v)<1e-4 for v in p.values()): continue
    r=float(f[8]); st=min(1.5,max(0.1,0.03*r))
    for k,ax in ((2,'x'),(3,'y'),(4,'z')): f[k]=fmt(float(f[k])+p[(ax,None)]*st,4)
    f[8]=fmt(r*(1+0.1*p[('r',None)]),4)
    I=float(f[12]); col=np.array([float(f[9]),float(f[10]),float(f[11])])*I*np.array([1+p[('s',c)] for c in range(3)])
    I2=col.max(); col=col/I2
    f[9],f[10],f[11]=[fmt(c,4) for c in col]; f[12]=fmt(I2,5)
    lines[i]=' '.join(f).encode('latin1'); n+=1
open(sys.argv[3],'wb').write(b'\n'.join(lines))
print(n,'lamp lines changed')
