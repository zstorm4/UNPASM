# two.py <base> <out> <item>:<ref> ...: items moved one after another, each before its ref (+ref: after)...
import sys
L=[l.split()[0] for l in open(sys.argv[1])]
for z in sys.argv[3:]:
    i,r=z.split(':'); L.remove(i); k=L.index(r.lstrip('+'))+(r[0]=='+'); L.insert(k,i)
open(sys.argv[2],'w').write(''.join(x+'\t0\n' for x in L))
