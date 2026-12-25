import math,subprocess,os
A='/home/user/work/we05m/agentD'
def load(f):
    L=[]
    for l in open(f):
        w=l.split()
        if len(w)<17: continue
        L.append(dict(name=w[0],t=int(w[1]),pos=[float(x) for x in w[2:5]],dir=[float(x) for x in w[5:8]],r=float(w[8]),col=[float(x) for x in w[9:12]],i=float(w[12]),inn=float(w[13]),out=float(w[14]),fl=w[15],mo=w[16]))
    return L
def fmt(x): return repr(float(x))
def save(f,L):
    with open(f,'w') as o:
        for l in L: o.write(' '.join([l['name'],str(l['t'])]+[fmt(x) for x in l['pos']+l['dir']+[l['r']]+l['col']+[l['i'],l['inn'],l['out']]]+[l['fl'],l['mo']])+'\n')
def cnt(files,aid=None,env=None):
    aid=aid or os.environ.get('AID',A+'/base/we05multi05.aid')
    import shutil
    tot=sum(e.stat().st_size for e in os.scandir(A+'/lc'))
    if tot>1.5e9:
        for e in os.scandir(A+'/lc'): os.remove(e.path)
    r=subprocess.run([A+'/sim/cnt',A+'/scene.bin',aid,A+'/ret']+files,capture_output=True,text=True,cwd=A+'/sim',env=env)
    out={}
    for line in r.stdout.splitlines():
        f,rest=line.split(': ',1); w=rest.split(); out[f]=(int(w[0]),int(w[5]))
    if r.returncode: print(r.stderr)
    return out
