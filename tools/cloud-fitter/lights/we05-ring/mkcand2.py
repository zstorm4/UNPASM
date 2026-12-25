# mkcand2.py <working light list> <out data file> [src data file]: the current data file with only light lines changed.
# Research 4 lamps are matched by order (R4_k = k-th non-lm light line); lines whose numbers are unchanged stay byte-identical; lights missing from the list are dropped.
import sys
SRC=sys.argv[3] if len(sys.argv)>3 else '/home/user/src/data/Worlds/we05multi05.txt'
lst,out=sys.argv[1:3]
n9=lambda x:'%.9g'%float(x)
L=open(SRC,newline='').read().split('\n')
isl=lambda l: not l.startswith('#') and len(l.split())>=13 and l.split()[1] in '0123'
new={}
for l in open(lst):
    w=l.split()
    if len(w)>=17: new[w[0]]=w
o=[]; k=0; used=set()
for l in L:
    if not isl(l): o.append(l); continue
    w=l.split(); key=w[0]
    if not key.startswith('lm'): k+=1; key='R4_%02d'%k
    q=new.get(key)
    if q is None: continue
    used.add(key)
    old=[float(x) for x in w[2:13]]; nw=[float(x) for x in q[2:13]]
    if w[1]==q[1] and all(abs(a-b)<=1e-7*max(1,abs(a)) for a,b in zip(old,nw)): o.append(l)
    else: o.append(' '.join(w[:2]+[n9(x) for x in nw]+w[13:]))
extra=[x for x in new if x not in used]; assert not extra, extra
open(out,'w',newline='').write('\n'.join(o))
print(out,'light lines',sum(1 for l in o if isl(l)))
