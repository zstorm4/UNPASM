# mvs.py <in> <out> <ref item> <items...>: items brought in this order before ref (or +ref: after it)...
import sys
L=[l.split()[0] for l in open(sys.argv[1])]; r=sys.argv[3]; I=sys.argv[4:]
for x in I: L.remove(x)
k=L.index(r.lstrip('+'))+(r[0]=='+'); L[k:k]=I
open(sys.argv[2],'w').write(''.join(x+'\t0\n' for x in L))
