# edit.py <moves pkl> <count> <out data file>: the current data file with "#! order" tokens moved (b's compiled id just before
# a's), each changed line's runs recompressed as LightData writes them; every other line byte-identical.
import sys,pickle,collections,re
sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s')
D='/home/user/work/we02/swarm/ownQ/ld/'
SRC='/home/user/src/data/Worlds/we02multi02.txt'
def key(c): return tuple(sorted(tuple(round(c[3*k+j]*100) for j in range(3)) for k in range(3)))
def ids(od='scan56_od.txt'):
    VK={}
    for l in open(D+od):
        i,tex,r,c=l.rstrip('\n').split('\t'); VK[int(i)]=key([float(x) for x in c.split(',')])
    IDK=collections.defaultdict(list)
    for l in open(D+'retail_ids.txt'):
        i,tex,L,c=l.rstrip('\n').split('\t')
        if L=='L': IDK[key([float(x) for x in c.split(',')])].append(i)
    return {v:IDK[k][0] for v,k in VK.items() if len(IDK.get(k,[]))==1}
def parse(tok):
    b,_,k=tok.partition('+'); v,m,c,i=b.split('.'); return (v,m,c,int(i),int(k or 1))
def fmt(v,m,c,i,k): return '%s.%s.%s.%d'%(v,m,c,i)+('+%d'%k if k>1 else '')
def split_at(toks,idt):
    # (the token list with the run holding idt cut so that idt is a token of its own; returns the list and idt's index)
    v,m,c,i=idt
    for n,t in enumerate(toks):
        tv,tm,tc,ti,tk=parse(t)
        if (tv,tm,tc)==(v,m,c) and ti<=i<ti+tk:
            new=[]
            if i>ti: new.append(fmt(v,m,c,ti,i-ti))
            new.append(fmt(v,m,c,i,1)); idx=n+len(new)-1
            if i+1<ti+tk: new.append(fmt(v,m,c,i+1,ti+tk-i-1))
            return toks[:n]+new+toks[n+1:],idx
    return None,None
def apply(moves,src=SRC,od='scan56_od.txt'):
    lines=open(src,'rb').read().decode().split('\n')
    OL={n:l.split()[2:] for n,l in enumerate(lines) if l.startswith('#! order ')}
    V=ids(od)
    def find(idv):
        t=idv.split('.'); t=(t[0],t[1],t[2],int(t[3]))
        for n,L in OL.items():
            L2,k=split_at(L,t)
            if L2 is not None: return n,L2,k,t
        raise KeyError(idv)
    changed=set(); log=[]
    for a,b in moves:
        ia=V[a]; ib=V[b]; assert ia.split('.')[:2]==ib.split('.')[:2]
        nb,L2,k,tb=find(ib); OL[nb]=L2[:k]+L2[k+1:]
        na,L2,k,ta=find(ia); OL[na]=L2[:k]+[fmt(*tb,1)]+L2[k:]
        changed|={na,nb}; log.append('%s before %s'%(ib,ia))
    for n in changed: lines[n]='#! order '+' '.join(OL[n])
    return '\n'.join(lines),log
if __name__=='__main__':
    moves=pickle.load(open(sys.argv[1],'rb'))[:int(sys.argv[2])]
    txt,log=apply(moves,*(sys.argv[4:6]))
    open(sys.argv[3],'wb').write(txt.encode())
    print('\n'.join(log))
