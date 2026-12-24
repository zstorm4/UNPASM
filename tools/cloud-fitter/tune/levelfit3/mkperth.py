# mkperth.py <data file> <out lights> <frac> [lamps]: copies moved +-frac x step (step = 0.03 r, 0.1..1.5) in x, y, z (names ~a/~b/~c plus,
# ~A/~B/~C minus) - extra exactly simulated options for kopt.py
import sys
L=open(sys.argv[1]).read().split('\n'); out=[L[0]]; extra=[]; fr=float(sys.argv[3])
ONLY=set(sys.argv[4].split(',')) if len(sys.argv)>4 else None
for l in L[1:]:
    if not l.strip() or l.startswith('#'): continue
    out.append(l); f=l.split(' ')
    if f[0]=='lmambient' or f[1] not in ('0','1') or (ONLY and f[0] not in ONLY): continue
    r=float(f[8]); st=min(1.5,max(0.1,0.03*r))
    for k,a,A in ((2,'a','A'),(3,'b','B'),(4,'c','C')):
        for s,nm in ((fr*st,a),(-fr*st,A)):
            g=list(f); g[0]=f[0]+'~'+nm; g[k]='%.4f'%(float(f[k])+s); extra.append(' '.join(g))
open(sys.argv[2],'w').write('\n'.join(out+extra)+'\n')
print(len(out)-1,'lamps,',len(extra),'copies')
