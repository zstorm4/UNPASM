# exm.py <res.csv> <cell> <n> : like exc.py, but only blocks the simulator vouches for (w/mask.txt), floor flo/l2.csv
import csv,sys,collections
sk=set(int(x) for x in open('w/mask.txt') if x.strip()); SZ=[(256,256),(256,256),(512,256),(256,256),(256,256),(256,256)]; base=[0]
for w,h in SZ: base.append(base[-1]+w*h//16)
def load(f):
    G=collections.defaultdict(lambda:[0,0.0,0,0,0])
    for r in csv.DictReader(open(f)):
        m=int(r['map'])
        if m<0 or base[m]+int(r['y'])//4*(SZ[m][0]//4)+int(r['x'])//4 in sk: continue
        n=[float(r[k]) for k in('nx','ny','nz')]; a=max(range(3),key=lambda i:abs(n[i])); k=('T' if m>3 else ' ')+'xyz'[a]+('+' if n[a]>0 else '-'); k=(k,)+tuple(int(float(r['p'+c])//cell*cell) for c in 'xyz'); g=G[k]; g[0]+=1
        for i,(c,s) in enumerate(zip('RGB',(2.6,1.4,2.6))):
            t=int(r['r'+c]); d=int(r['o'+c])-t
            if t<=(20 if c=='G' else 24): d=max(0,int(r['o'+c])-(20 if c=='G' else 22))
            g[1]+=min((d/s)**2,16); g[2+i]+=d
    return G
cell=float(sys.argv[2]); F=load('flo/l2.csv'); A=load(sys.argv[1]); print('total %.0f floor %.0f'%(sum(g[1] for g in A.values()),sum(g[1] for g in F.values())))
for x,k in sorted(((g[1]-F[k][1],k) for k,g in A.items()),reverse=True)[:int(sys.argv[3])]: g=A[k]; print('%6.0f (floor %5.0f) %s n %d ours-retail %+.1f/%+.1f/%+.1f'%(x,F[k][1],k,g[0],g[2]/g[0],g[3]/g[0],g[4]/g[0]))
