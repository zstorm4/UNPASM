# mkcand.py <sim light list> <out data file>: the current data file with only its light lines changed to the list's
# (lights matched by unique name; lines whose name repeats -- Research 4's own lamps -- stay byte-identical; lights missing from the list are dropped)
import sys,collections
SRC='/home/user/src/data/Worlds/we05multi05.txt'
lst,out=sys.argv[1:3]
def n9(x): return '%.9g'%float(x)
L=open(SRC,newline='').read().split('\n')
islight=lambda l: not l.startswith('#') and len(l.split())>=13 and l.split()[1] in '0123'
names=collections.Counter(l.split()[0] for l in L if islight(l))
new={}
for l in open(lst):
    w=l.split()
    if len(w)>=17: new.setdefault(w[0],[]).append(w)
o=[]; seen=set()
for l in L:
    if not islight(l): o.append(l); continue
    w=l.split()
    if names[w[0]]>1: o.append(l); continue
    q=new.get(w[0])
    if q is None: continue
    q=q[0]; seen.add(w[0])
    old=[float(x) for x in w[2:13]]; nw=[float(x) for x in q[2:13]]
    if w[1]==q[1] and all(abs(a-b)<=1e-7*max(1,abs(a)) for a,b in zip(old,nw)): o.append(l)
    else: o.append(' '.join(w[:2]+[n9(x) for x in nw]+w[13:]))
miss=[k for k in new if names.get(k,0)==1 and k not in seen]; extra=[k for k in new if names.get(k,0)==0]
assert not extra, ('lights not in the data file',extra)
open(out,'w',newline='').write('\n'.join(o))
print(out, 'light lines', sum(1 for l in o if islight(l)))
