import sys,re
L=open(sys.argv[1]).read().split('\n')
i=int(sys.argv[2])
comp=L[i].split('compiled: ')[1].split()
skel=L[i+1].split('skeleton: ')[1].split()
info={}
for c in comp:
    m=re.match(r'([\d,]+)\[(.*)\]',c); f=tuple(map(int,m.group(1).split(',')))
    inf=None if m.group(2)=='-' else m.group(2).split(':')
    k=frozenset(f); info.setdefault(k,[]).append((f,inf))
last={}
for t,s in enumerate(skel):
    f=tuple(map(int,s.split(','))); k=frozenset(f)
    f0,inf=info[k][0]
    if inf is None: continue
    pk,o,c=inf[0],int(inf[1]),int(inf[2])
    if f[0]!=c: print('corner off',t,f,inf)
    if pk in last and o<last[pk][0]: print('packet off',t,f,inf,'after',last[pk])
    else: last[pk]=(o,t,f)
