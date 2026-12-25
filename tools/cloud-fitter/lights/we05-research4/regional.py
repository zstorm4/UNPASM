# regional.py ref.csv cand.csv x,y,z;x,y,z... radius : near the points, control error vs predicted (control + cand-ref) error
import sys,csv,math
def load(p):
    d={}
    with open(p) as f:
        r=csv.reader(f); h=next(r)
        for row in r:
            v=list(map(float,row)); d[int(v[17])]=v
    return d
A=load(sys.argv[1]); B=load(sys.argv[2])
pts=[tuple(map(float,s.split(','))) for s in sys.argv[3].split(';')]; R=float(sys.argv[4])
n=0; sc=[0]*3; sp=[0]*3; dot=[0]*3; mv=0
for k,a in A.items():
    if k not in B: continue
    p=a[0:3]
    if min(math.dist(p,q) for q in pts)>R: continue
    if len(sys.argv)>5 and a[9]<=16 and a[10]<=20 and a[11]<=27: continue
    b=B[k]; n+=1
    for c in range(3):
        ret=a[6+c]; pas=a[9+c]; d=b[12+c]-a[12+c]
        sc[c]+=(pas-ret)**2; sp[c]+=(min(255,max(0,pas+d))-ret)**2; dot[c]+=d*(ret-pas)
        if d: mv+=1
print('n=%d moved channel-samples=%d'%(n,mv))
print('control RMS  %.2f/%.2f/%.2f'%tuple(math.sqrt(x/max(n,1)) for x in sc))
print('predicted RMS %.2f/%.2f/%.2f'%tuple(math.sqrt(x/max(n,1)) for x in sp))
print('sum delta*(retail-control) %.0f/%.0f/%.0f (positive: the change moves toward retail)'%tuple(dot))
