# predict.py base.csv cand.csv [...]: per sample, predicted pasm = pasm control + (sim cand - sim base); RMS against retail,
# exact-match share, and the same for the control. Also by region of the change (samples whose sim value moved).
import sys, csv, math
def load(p):
    d={}
    with open(p) as f:
        r=csv.reader(f); h=next(r); ix={k:i for i,k in enumerate(h)}
        for row in r:
            k=int(row[ix['k']]); d[k]=(tuple(int(row[ix[c]]) for c in ('rR','rG','rB')),tuple(int(row[ix[c]]) for c in ('pR','pG','pB')),tuple(int(row[ix[c]]) for c in ('oR','oG','oB')),(float(row[0]),float(row[1]),float(row[2])))
    return d
B=load(sys.argv[1])
def stats(pairs):
    n=0; sq=[0,0,0]; sm=[0,0,0]; ex=0
    for a,b in pairs:
        n+=1; e=True
        for c in range(3):
            d=a[c]-b[c]; sq[c]+=d*d; sm[c]+=d
            if d: e=False
        ex+=e
    n=max(n,1)
    return 'RMS %.3f/%.3f/%.3f mean %+.3f/%+.3f/%+.3f exact %.2f%% n=%d'%(*(math.sqrt(x/n) for x in sq),*(x/n for x in sm),100*ex/n,n)
print('control pasm vs retail:', stats((v[1],v[0]) for v in B.values()))
for p in sys.argv[2:]:
    C=load(p)
    pred={}; moved=[]
    for k,v in B.items():
        if k not in C: continue
        dd=[C[k][2][c]-v[2][c] for c in range(3)]
        q=tuple(max(0,min(255,v[1][c]+dd[c])) for c in range(3))
        pred[k]=q
        if any(dd): moved.append(k)
    print(p)
    print('  predicted vs retail     :', stats((pred[k],B[k][0]) for k in pred))
    print('  moved samples: %d; control there:'%len(moved), stats((B[k][1],B[k][0]) for k in moved))
    print('  moved samples, predicted   :', stats((pred[k],B[k][0]) for k in moved))
