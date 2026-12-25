# cmpc.py <retail csv> <bake csv>: colour bytes that differ, by kind; joined by line, falling back on place+normal
import sys,collections
a=[l.rstrip().split(',') for l in open(sys.argv[1])]; b=[l.rstrip().split(',') for l in open(sys.argv[2])]
al=len(a)==len(b) and all(x[:7]==y[:7] for x,y in zip(a,b)); mv=sum(x[:7]!=y[:7] for x,y in zip(a,b)); print(len(a),len(b),'aligned' if al else 'NOT aligned, %d lines'%mv)
n=0;by=0;h=collections.Counter();k=collections.Counter();sg=collections.Counter()
for x,y in zip(a,b):
    d=[int(q)-int(p) for p,q in zip(x[7:10],y[7:10])]
    if any(d):
        n+=1;by+=sum(q!=0 for q in d);h[max(map(abs,d))]+=1;k[x[0]]+=1;sg['+' if sum(d)>0 else '-']+=1
        if max(map(abs,d))>1 or '-v' in sys.argv: print(x[0],*[round(float(q),2) for q in x[1:7]],'retail',*x[7:10],'ours',*y[7:10])
print(n,'vertices',by,'bytes; largest step',dict(h),'signs',dict(sg)); print(dict(k))
