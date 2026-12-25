import math
def comm():
    C=[]
    for l in open('/home/user/src/data/Worlds/wewccomm_01.txt'):
        w=l.split()
        if len(w)>=13 and w[1] in '0123' and not l.startswith('#'):
            try: C.append(dict(name=w[0],t=int(w[1]),pos=[float(x) for x in w[2:5]],r=float(w[8]),col=[float(x) for x in w[9:12]],i=float(w[12])))
            except: pass
    return C
def load(f):
    L=[]
    for l in open(f):
        w=l.split(); L.append(dict(name=w[0],t=int(w[1]),pos=[float(x) for x in w[2:5]],dir=[float(x) for x in w[5:8]],r=float(w[8]),col=[float(x) for x in w[9:12]],i=float(w[12]),inn=float(w[13]),out=float(w[14]),fl=w[15],mo=w[16]))
    return L
def save(f,L):
    with open(f,'w') as o:
        for l in L: o.write(' '.join([l['name'],str(l['t'])]+[repr(float(x)) for x in l['pos']+l['dir']+[l['r']]+l['col']+[l['i'],l['inn'],l['out']]]+[l['fl'],l['mo']])+'\n')
def near(C,p,d=4,r=None):
    b=[c for c in C if c['t']==1 and math.dist(c['pos'],p)<d and (r is None or abs(c['r']-r)<.5)]
    return min(b,key=lambda c: math.dist(c['pos'],p)) if b else None
