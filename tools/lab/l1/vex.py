# vex.py <vl csv>...: vertex-lit corner values (R, G, B apart) equal to retail's, one step off, more; without the corners by the waterfall (x > 440) too
import sys
for fn in sys.argv[1:]:
    V=[[int(float(v)) if i>2 else float(v) for i,v in enumerate(l.split(','))] for l in open(fn)]
    for n,q in (('all',V),('x < 440',[v for v in V if v[0]<440])):
        d=[max(abs(v[3+c]-v[6+c]) for c in range(3)) for v in q]; e=[abs(v[3+c]-v[6+c]) for v in q for c in range(3)]
        print('%s %-8s %4d corners: exact %d, one step %d, 2-4 %d, more %d | values off %d of %d'%(fn,n,len(q),d.count(0),d.count(1),sum(2<=x<=4 for x in d),sum(x>4 for x in d),sum(x>0 for x in e),len(e)))
