# exc.py <res.csv> [cell] [n] : robust squared error by surface cell above the compression floor (flo/l2.csv)
import csv,sys,collections
def load(f):
    G=collections.defaultdict(lambda:[0,0.0,0,0,0])
    for r in csv.DictReader(open(f)):
        if r['map']=='-1': continue
        n=[float(r[k]) for k in('nx','ny','nz')]; a=max(range(3),key=lambda i:abs(n[i])); k=('xyz'[a]+('+' if n[a]>0 else '-'),)+tuple(int(float(r['p'+c])//cell*cell) for c in 'xyz'); g=G[k]; g[0]+=1
        for i,(c,s) in enumerate(zip('RGB',(2.6,1.4,2.6))):
            t=int(r['r'+c]); d=int(r['o'+c])-t
            if t<=(20 if c=='G' else 24): d=max(0,int(r['o'+c])-(20 if c=='G' else 22))
            g[1]+=min((d/s)**2,9); g[2+i]+=d
    return G
cell=float(sys.argv[2]) if len(sys.argv)>2 else 80; F=load('flo/l2.csv'); A=load(sys.argv[1]); T=sum(g[1] for g in A.values()); TF=sum(g[1] for g in F.values()); print('total %.0f floor %.0f'%(T,TF))
e=sorted(((g[1]-F[k][1],k) for k,g in A.items()),reverse=True)
for x,k in e[:int(sys.argv[3]) if len(sys.argv)>3 else 40]: g=A[k]; print('%6.0f (floor %5.0f) %s n %d mean ours-retail %+.1f/%+.1f/%+.1f'%(x,F[k][1],k,g[0],g[2]/g[0],g[3]/g[0],g[4]/g[0]))
