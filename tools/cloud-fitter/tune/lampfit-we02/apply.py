# apply.py <base data file> <sol> <out> [frac] [only lamps,..] : write a data file with the solution's lamp changes (lamp lines only, rest byte-identical)
import sys,pickle
base,solf,out=sys.argv[1:4]; FR=float(sys.argv[4]) if len(sys.argv)>4 else 1.0
only=set(sys.argv[5].split(',')) if len(sys.argv)>5 and sys.argv[5] else None
lamps,sol,PARAMS=pickle.load(open(solf,'rb'))
raw=open(base,'rb').read().decode('latin1'); lines=raw.split('\n'); o=[]
def fmt(v): s=('%.5f'%v).rstrip('0').rstrip('.'); return s if s not in('-0','') else '0'
for L in lines:
    a=L.split(' ')
    if L.startswith('#') or len(a)<13 or a[0] not in sol or (only and a[0] not in only): o.append(L); continue
    s=sol[a[0]]; f=[float(x) for x in a[2:13]]
    dp=min(0.4,0.1*f[6])
    for i,p in enumerate('xyz'):
        if p in s: f[i]+=FR*s[p]*dp
    if 'r' in s: f[6]*=1+FR*s['r']*0.1
    col=f[7:10]; inten=f[10]
    if 'k' in s: inten*=1+FR*s['k']
    else:
        c=[col[i]*(1+FR*s.get('k%d'%i,0)) for i in range(3)]; mx=max(c); col=[x/mx for x in c]; inten*=mx
    f[7:10]=col; f[10]=inten
    o.append(' '.join(a[:2]+[fmt(v) for v in f]+a[13:]))
open(out,'wb').write('\n'.join(o).encode('latin1'))
