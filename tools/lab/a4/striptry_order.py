import re,sys,subprocess
L=open('s39.out').read().split('\n')
comp=[l for l in L if 'inv: 80 faces' in l][0]
F={int(m.group(1)):[int(x) for x in m.group(2).split(',')] for m in re.finditer(r' (\d+):(\d+,\d+,\d+)\[',comp)}
ordl=[l for l in L if 'inv: order:' in l][0].split('order:')[1].split()
order=[(int(t.split('r')[0]),int(t.split('r')[1])) for t in ordl]
def run(order):
    args=[]
    for i,r in order:
        f=F[i]; args.append('%d,%d,%d'%(f[r%3],f[(r+1)%3],f[(r+2)%3]))
    out=subprocess.run(['./c20/lmtools.exe','striptry']+args,capture_output=True,text=True).stdout
    return out
def faces(out):
    key={tuple(sorted(v)):i for i,v in F.items()}
    res=[]
    for l in out.split('\n'):
        if l.startswith('strip:'):
            res.append([key.get(tuple(sorted(map(int,x.split(',')))), '?') for x in l.split()[1:]])
        if l.startswith('list:'):
            res.insert(0,['L']+sorted(key.get(tuple(sorted(map(int,x.split(',')))),'?') for x in l.split()[1:]))
    return res
if __name__=='__main__':
    o=order
    if len(sys.argv)>1: exec(open(sys.argv[1]).read())
    for s in faces(run(o)): print(' '.join(map(str,s)))
