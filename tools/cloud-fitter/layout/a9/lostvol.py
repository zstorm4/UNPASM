import csv,sys
def at(d):
    out={}
    for r in csv.DictReader(open('/home/user/work/we06/swarm/agent9/%s/pk.csv'%d)):
        k=(r['vol'],tuple(sorted((round(float(r['mu%d'%c]),1),round(float(r['mv%d'%c]),1)) for c in range(3))))
        out[k]=all(abs(float(r['m'+q])-float(r[q]))<0.6 for q in ('u0','v0','u1','v1','u2','v2'))
    return out
A=at('committed')
for d in sys.argv[1:]:
    B=at(d); res={}
    for k in A:
        v=k[0]; f,l=res.get(v,(0,0))
        if A[k] and not B.get(k,False): l+=1
        if not A[k] and B.get(k,False): f+=1
        res[v]=(f,l)
    print(d,'(fixed,lost) per vol',res)
