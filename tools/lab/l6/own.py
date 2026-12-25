import csv,collections,sys
rd=lambda f:{(r['map'],r['x'],r['y']):r for r in csv.DictReader(open(f)) if r['map']!='-1'}
a,b=rd('w/n1x.csv'),rd(sys.argv[1]); er=lambda r:sum(min((int(r['o'+c])-int(r['r'+c]))**2,2500) for c in 'RGB'); C=collections.defaultdict(lambda:[0,0,0]); n=0
for k in a:
    if k in b and any(a[k][c]!=b[k][c] for c in('oR','oG','oB')):
        n+=1; p=a[k]; g=C[(k[0],)+tuple(round(float(p[c])/40)*40 for c in('px','py','pz'))]; g[0]+=1; g[1]+=er(p); g[2]+=er(b[k])
print('texels changed',n,'places',len(C)); s=sorted(C.items(),key=lambda x:x[1][2]-x[1][1])
for k,g in s[:22]: print('better reversed',k,'n',g[0],'sq',g[1],'->',g[2])
print('worse reversed: %d places, better: %d places, sums %d / %d'%(sum(g[2]>g[1] for g in C.values()),sum(g[2]<g[1] for g in C.values()),sum(g[2]-g[1] for g in C.values() if g[2]>g[1]),sum(g[1]-g[2] for g in C.values() if g[2]<g[1])))
