# perlamp.py base.csv cand.csv lights names... : changed non-dark samples assigned to the nearest named lamp
import csv,math,sys
def load(p):
    d={}
    with open(p) as f:
        r=csv.reader(f); next(r)
        for row in r:
            v=list(map(float,row)); d[int(v[17])]=v
    return d
A=load(sys.argv[1]); B=load(sys.argv[2])
lamps={}
for ln in open(sys.argv[3]):
    f=ln.split()
    if ln.startswith('#') or len(f)<13: continue
    lamps[f[0]]=tuple(map(float,f[2:5]))
names=sys.argv[4].split(',')
pts=[(n,lamps[n]) for n in names]
acc={n:[0,0.0,0.0,0.0] for n in names}
for k,a in A.items():
    b=B.get(k)
    if b is None or (a[9]<=16 and a[10]<=20 and a[11]<=27): continue
    d=[b[12+c]-a[12+c] for c in range(3)]
    if not any(d): continue
    n=min(pts,key=lambda t:math.dist(a[0:3],t[1]))[0]; s=acc[n]; s[0]+=1
    for c in range(3):
        ret=a[6+c]; pas=a[9+c]; s[1]+=(pas-ret)**2; s[2]+=(min(255,max(0,pas+d[c]))-ret)**2; s[3]+=d[c]*(ret-pas)
for n in names:
    s=acc[n]
    if s[0]: print('%s n=%6d control RMS %.2f predicted %.2f  toward-retail %+.0f'%(n,s[0],math.sqrt(s[1]/s[0]/3),math.sqrt(s[2]/s[0]/3),s[3]))
