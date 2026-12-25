import csv,sys
f,x0,x1,y0,y1,z0,z1,nrm=sys.argv[1],*map(float,sys.argv[2:8]),sys.argv[8]; ax=sys.argv[9] if len(sys.argv)>9 else 'xz'; t=sys.argv[10] if len(sys.argv)>10 else 'G'
R=[r for r in csv.DictReader(open(f)) if r['map']!='-1']; G={}
i='xyz'.index(nrm[0]); s=1 if nrm[1]=='+' else -1
for r in R:
    p=[float(r['p'+c]) for c in 'xyz']; n=float(r['n'+nrm[0]])*s
    if x0<=p[0]<=x1 and y0<=p[1]<=y1 and z0<=p[2]<=z1 and n>.85: G[(round(p['xyz'.index(ax[1])]/8.8),round(p['xyz'.index(ax[0])]/8.8))]=r['r'+t]+'/'+r['o'+t]
zs=sorted({k[0] for k in G}); xs=sorted({k[1] for k in G}); print('       '+' '.join('%7.0f'%(x*8.8) for x in xs))
for z in zs: print('%6.0f '%(z*8.8)+' '.join('%7s'%G.get((z,x),'') for x in xs))
