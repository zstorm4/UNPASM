import sys
LD='/home/user/work/we06/tune/ownpert33c.ld'
f=open(LD); names=f.readline().split()[2:]
MAPN=['0016','0026','0036','0046']
want={(MAPN[int(a.split(',')[0])]+'multi06',int(a.split(',')[2]),int(a.split(',')[1])) for a in sys.argv[1:]}  # args m,y,x
base={}
for L in open('/home/user/work/we06/tune/b33c.txt'):
    a=L.split()
    if len(a)>=13 and not L.startswith('#'): base[a[0]]=a
for L in f:
    a=L.split()
    if (a[0],int(a[1]),int(a[2])) not in want: continue
    print(a[0],'u',a[1],'v',a[2],'fields',a[3:6])
    ent=[]
    for t in a[6:]:
        n,val=t.split(':'); x=[float(q) for q in val.split('/')]
        if n=='sky': ent.append(('sky',x)); continue
        nm=names[int(n)]
        if nm.startswith('q'): continue
        ent.append((nm,x))
    ent.sort(key=lambda e:-sum(e[1]))
    tot=[sum(e[1][c] for e in ent) for c in range(3)]
    print('  total raw',[round(v,1) for v in tot])
    for nm,x in ent[:8]:
        b=base.get(nm); print('  %-10s %s'%(nm,[round(v,1) for v in x]),' '.join(b[1:15]) if b else '')
