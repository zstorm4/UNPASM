# link.py - reads and writes light lists (a line a light: name type x y z dx dy dz radius r g b strength inner outer flags motif)
def load(f):
    L=[]
    for l in open(f):
        w=l.split(); L.append(dict(name=w[0],t=int(w[1]),pos=[float(x) for x in w[2:5]],dir=[float(x) for x in w[5:8]],r=float(w[8]),col=[float(x) for x in w[9:12]],i=float(w[12]),inn=float(w[13]),out=float(w[14]),fl=w[15],mo=w[16]))
    return L
def save(f,L):
    with open(f,'w') as o:
        for l in L: o.write(' '.join([l['name'],str(l['t'])]+[repr(float(x)) for x in l['pos']+l['dir']+[l['r']]+l['col']+[l['i'],l['inn'],l['out']]]+[l['fl'],l['mo']])+'\n')
