# mkpertm.py <data file> <out lights> [lamps]: like mkpert.py but copies moved -step in x, y, z and radius x0.9 (names name~X/~Y/~Z/~R)
import sys
L=open(sys.argv[1]).read().split('\n'); out=[L[0]]; extra=[]
ONLY=set(sys.argv[3].split(',')) if len(sys.argv)>3 else None
for l in L[1:]:
    if not l.strip() or l.startswith('#'): continue
    out.append(l); f=l.split(' ')
    if f[0]=='lmambient' or f[1] not in ('0','1') or (ONLY and f[0] not in ONLY): continue
    r=float(f[8]); st=min(1.5,max(0.1,0.03*r))
    for k,ax in ((2,'X'),(3,'Y'),(4,'Z')):
        g=list(f); g[0]=f[0]+'~'+ax; g[k]='%.4f'%(float(f[k])-st); extra.append(' '.join(g))
    g=list(f); g[0]=f[0]+'~R'; g[8]='%.4f'%(r*0.9); extra.append(' '.join(g))
open(sys.argv[2],'w').write('\n'.join(out+extra)+'\n')
print(len(out)-1,'lamps,',len(extra),'copies')
