# mkpertg.py <data file> <out lights> <frac> <rup> <rdown> <6 move tags +x+y+z-x-y-z> <2 radius tags up,down> [lamps]: option copies for
# kopt.py: moved +-frac x step in x, y, z and radius x rup / x rdown (frac 0 or r 1 = none of that kind)
import sys
L=open(sys.argv[1]).read().split('\n'); out=[L[0]]; extra=[]; fr=float(sys.argv[3]); ru=float(sys.argv[4]); rd=float(sys.argv[5]); mt=sys.argv[6]; rt=sys.argv[7]
ONLY=set(sys.argv[8].split(',')) if len(sys.argv)>8 else None
for l in L[1:]:
    if not l.strip() or l.startswith('#'): continue
    out.append(l); f=l.split(' ')
    if f[0]=='lmambient' or f[1] not in ('0','1') or (ONLY and f[0] not in ONLY): continue
    r=float(f[8]); st=min(1.5,max(0.1,0.03*r))
    if fr:
        for i,k in enumerate((2,3,4)):
            for s,nm in ((fr*st,mt[i]),(-fr*st,mt[i+3])):
                g=list(f); g[0]=f[0]+'~'+nm; g[k]='%.4f'%(float(f[k])+s); extra.append(' '.join(g))
    for fac,nm in ((ru,rt[0]),(rd,rt[1])):
        if fac!=1: g=list(f); g[0]=f[0]+'~'+nm; g[8]='%.4f'%(r*fac); extra.append(' '.join(g))
open(sys.argv[2],'w').write('\n'.join(out+extra)+'\n')
print(len(out)-1,'lamps,',len(extra),'copies')
