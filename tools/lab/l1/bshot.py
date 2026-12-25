# bshot.py <copy.lmv>...: retail - bake over the shooter's form factor on the floor in front of it = how much stronger retail's bounce is than the bake's
import gzip,struct,sys
def run(fn):
    b=gzip.open(fn).read(); m,na,nb,nt=struct.unpack_from('<4I',b,0); o=16; I=[]
    for i in range(na+nb):
        w,h=struct.unpack_from('<2H',b,o); o+=4; I.append((w,h,o)); o+=w*h*3
    R=[]
    for l in open('fit/bf.csv'):
        p,x,y,f=l.split(','); p,x,y,f=int(p),int(x),int(y),float(f)
        if not 6e-5<f<1e-2: continue
        i=(y*I[p][0]+x)*3; r=b[I[p][2]+i:I[p][2]+i+3]; s=b[I[na+p][2]+i:I[na+p][2]+i+3]
        if max(r)>246 or max(s)>246: continue
        R.append((f,[r[c]-s[c] for c in range(3)]))
    for c in range(3):
        n=sum(f*d[c] for f,d in R); q=sum(f*f for f,d in R); v=sorted(d[c]/f for f,d in R)
        print(fn,'RGB'[c],'retail - bake: least squares %+.0f, median %+.0f, quartiles %+.0f %+.0f'%(n/q,v[len(v)//2],v[len(v)//4],v[3*len(v)//4]),len(R),'texels')
for fn in sys.argv[1:]: run(fn)
