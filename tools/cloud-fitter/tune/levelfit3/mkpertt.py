# mkpertt.py <data file> <out lights> <delta> [lamps]: copies moved +-delta units in x, y, z (names ~a/~b/~c plus, ~A/~B/~C minus), to find
# lamps whose light changes far faster for a tiny move than the step-sized derivative says (grazing surfaces)
import sys
L=open(sys.argv[1]).read().split('\n'); out=[L[0]]; extra=[]; dl=float(sys.argv[3])
ONLY=set(sys.argv[4].split(',')) if len(sys.argv)>4 else None
for l in L[1:]:
    if not l.strip() or l.startswith('#'): continue
    out.append(l); f=l.split(' ')
    if f[0]=='lmambient' or f[1] not in ('0','1') or (ONLY and f[0] not in ONLY): continue
    for k,a,A in ((2,'a','A'),(3,'b','B'),(4,'c','C')):
        for s,nm in ((dl,a),(-dl,A)):
            g=list(f); g[0]=f[0]+'~'+nm; g[k]='%.4f'%(float(f[k])+s); extra.append(' '.join(g))
open(sys.argv[2],'w').write('\n'.join(out+extra)+'\n')
print(len(out)-1,'lamps,',len(extra),'copies')
