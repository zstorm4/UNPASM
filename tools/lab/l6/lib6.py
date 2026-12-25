import gzip,struct,csv
def lmv(p):
    b=gzip.open(p,'rb').read(); na,nb=struct.unpack_from('<2i',b,4); o=None
    # header: magic, na, nb, nt
    nt=struct.unpack_from('<i',b,12)[0]; o=16; W=[];H=[];I=[]
    for i in range(na+nb):
        w,h=struct.unpack_from('<2H',b,o); o+=4; W.append(w);H.append(h); I.append(b[o:o+w*h*3]); o+=w*h*3
    assert len(b)-o==nt*100,(len(b)-o,nt)
    return na,nb,W,H,I
def raw(p):
    R=[]
    with open(p) as f:
        next(f)
        for l in f:
            x=l.split(','); R.append((int(x[0]),int(x[1]),int(x[2]),int(x[3]),[float(v) for v in x[4:19]]))
    return R
