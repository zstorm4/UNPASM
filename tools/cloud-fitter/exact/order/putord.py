# putord.py <data in> <orders: "material t,t,t..." a line> <data out>: the "#! walk tris" items of those kinds in the new orders
import sys,re
def expand(it):
    o=[]
    for x in it:
        if '+' in x:
            m=re.match(r'^(\d+)\.(\d+)\.(\d+)([a-z])\+(\d+)$',x); o+=['%s.%s.%d%s'%(m[1],m[2],int(m[3])+k,m[4]) for k in range(int(m[5]))]
        else: o.append(x)
    return o
def runs(o):
    r=[]; i=0
    while i<len(o):
        m=re.match(r'^(\d+)\.(\d+)\.(\d+)([a-z])$',o[i]); n=1
        if m:
            while i+n<len(o) and o[i+n]=='%s.%s.%d%s'%(m[1],m[2],int(m[3])+n,m[4]): n+=1
        r.append(o[i]+('+%d'%n if n>1 else '')); i+=n
    return r
O={int(l.split()[0]):[int(x) for x in l.split()[1].split(',')] for l in open(sys.argv[2])}
s=open(sys.argv[1],newline='').read(); nl='\r\n' if '\r\n' in s else '\n'; T=s.split(nl); k=-1; L={}
for n,l in enumerate(T):
    if l.startswith('#! walk kind '): k+=1
    if l.startswith('#! walk tris '): L.setdefault(k,[]).append(n)
drop=set()
for k,o in O.items():
    it=[x for n in L[k] for x in expand(T[n][13:].split())]; assert len(it)==len(o),(k,len(it),len(o))
    if o==list(range(len(o))): continue
    T[L[k][0]]='#! walk tris '+' '.join(runs([it[i] for i in o])); drop|=set(L[k][1:]); print('kind',k,'moved',sum(1 for i,x in enumerate(o) if i!=x))
open(sys.argv[3],'w',newline='').write(nl.join(l for n,l in enumerate(T) if n not in drop))
