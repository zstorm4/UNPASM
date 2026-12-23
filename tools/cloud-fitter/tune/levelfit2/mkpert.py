# mkpert.py <data file> <out lights> : every lamp line plus, for each fittable lamp, copies moved +step in x, y, z and radius x1.1 (names name~x/~y/~z/~r)
import sys,math
L=open(sys.argv[1]).read().split('\n'); out=[L[0]]; extra=[]
ONLY=set(sys.argv[3].split(',')) if len(sys.argv)>3 else None
PADS=[(-31.5,-7.6,78.2),(-226.8,-2.4,-17.3)]
for l in L[1:]:
    if not l.strip() or l.startswith('#'): continue
    out.append(l); f=l.split(' ')
    if f[0]=='lmambient' or f[1] not in ('0','1') or (ONLY and f[0] not in ONLY): continue
    x,y,z,r=float(f[2]),float(f[3]),float(f[4]),float(f[8])
    st=min(1.5,max(0.1,0.03*r))
    for k,ax in ((2,'x'),(3,'y'),(4,'z')):
        g=list(f); g[0]=f[0]+'~'+ax; g[k]='%.4f'%(float(f[k])+st); extra.append(' '.join(g))
    g=list(f); g[0]=f[0]+'~r'; g[8]='%.4f'%(r*1.1); extra.append(' '.join(g))
open(sys.argv[2],'w').write('\n'.join(out+extra)+'\n')
print(len(out)-1,'lamps,',len(extra),'copies')
