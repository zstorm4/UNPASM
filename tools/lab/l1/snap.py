# snap.py <in> <out>: energies within 9% of 48/60/80/120/160 -> that; floods 500; strips 160
import sys
o=[]
for l in open(sys.argv[1]):
    p=l.split()
    if len(p)>12 and l[0]!='#':
        e=float(p[8])*float(p[12]); n=p[0]; s=min((48,60,80,120,160),key=lambda v:abs(v/e-1))
        if n[:2]=='st': s=160
        elif n[:2]=='fl': p[8]='100'; p[12]='5'; s=None
        elif n[0] in 'uc' and n not in('ug109',) or abs(s/e-1)>.09: s=None
        if s: p[8]='40'; p[12]='%g'%(s/40)
        l=' '.join(p)+'\n'
    o.append(l)
open(sys.argv[2],'w',newline='\n').write(''.join(o))
