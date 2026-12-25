# putlights.py <data file> <light list> <out>: the data file with its light lines replaced (lines of lights left alone stay as written; every '#' line stays)
import sys
src,lst,out=sys.argv[1:4]
def n9(x): return '%.9g'%float(x)
new=[l.split() for l in open(lst) if not l.startswith('sunlight')]   # (the sun comes from the master)
D={w[0]:w for w in new}; done=set(); o=[]; last=None
for l in open(src,newline=''):
    w=l.split()
    if l.startswith('#') or len(w)<13 or w[1] not in '0123': o.append(l); continue
    q=D.get(w[0]); last=len(o)
    if q is None: continue
    old=[float(x) for x in w[2:13]]; nw=[float(x) for x in q[2:13]]
    if w[1]==q[1] and all(abs(a-b)<=1e-6*max(1,abs(a)) for a,b in zip(old,nw)): o.append(l)
    else: o.append(' '.join(q[:2]+[n9(x) for x in q[2:13]]+w[13:])+('\r\n' if l.endswith('\r\n') else '\n'))
    done.add(w[0]); last=len(o)
nl='\r\n' if o[0].endswith('\r\n') else '\n'
o[last:last]=[' '.join(q[:2]+[n9(x) for x in q[2:13]])+nl for q in new if q[0] not in done]
open(out,'w',newline='').write(''.join(o))
