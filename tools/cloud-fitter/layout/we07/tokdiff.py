import sys
def exp(p):
    out=[]
    for l in open(p):
        if l.startswith('#! order '):
            for tok in l.split()[2:]:
                a,_,c=tok.partition('+'); c=int(c) if c else 1; q=a.split('.')
                for k in range(c): out.append('.'.join(q[:3]+[str(int(q[3])+k)]))
    return out
A=exp(sys.argv[1]); B=exp(sys.argv[2])
print('slots',len(A),len(B),'same multiset',sorted(A)==sorted(B))
import collections
d=collections.Counter(a.split('.')[0] for a,b in zip(A,B) if a!=b); print('changed slots per vol',dict(d))
