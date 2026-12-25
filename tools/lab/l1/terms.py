# terms.py <tri>...: texels of an origin triangle: sun / sky h / sky z / lamps / bounce raw terms (G), the live and retail bakes (sky1 folder)
import gzip,struct,sys,collections
b=gzip.open('w.lmv').read(); m,na,nb,nt=struct.unpack_from('<4I',b,0); o=16; I=[]
for i in range(na+nb):
    w,h=struct.unpack_from('<2H',b,o); o+=4; I.append((w,h,o)); o+=w*h*3
want=set(sys.argv[1:]); R=collections.defaultdict(list)
fh=open('raw_h.csv'); fz=open('raw_z.csv'); fn=open('raw_ns.csv'); next(fh); next(fz); next(fn)
for a,c,d in zip(fh,fz,fn):
    q=d.split(',',4)
    if q[3] not in want: continue
    h=a.split(','); z=c.split(','); n=d.split(','); lb=int(n[0]); x=int(n[1]); y=int(n[2])
    g=lambda i:b[I[i][2]+(y*I[i][0]+x)*3+1]
    s=float(n[8]); R[n[3]].append((x,y,s,(float(h[8])-s)/255*120,(float(z[8])-s)/255*135,float(n[5])+float(n[15]),float(n[11]),g(lb),g(lb-na)))
for t in sys.argv[1:]:
    r=R[t]; print('tri',t,len(r),'texels: x y sun skyh skyz lamps bounce | sum | live retail')
    for v in r[::max(1,len(r)//14)]: print('  %4d %4d  %6.1f %5.1f %5.1f %6.1f %5.1f | %6.1f | %3d %3d'%(v[0],v[1],*v[2:7],2.55+sum(v[2:7]),v[7],v[8]))
