# Build a candidate data file from we05's file: replace light lines by name with exact R4 lines (matched by position),
# optional ambient/sky edits, optional removals/additions. Only light lines (and sky "#! aid" lines if asked) change.
import sys, math, json
def parse(ln):
    f=ln.split()
    return f[0], int(f[1]), [float(x) for x in f[2:5]]
def lightlines(path):
    return [ln for ln in open(path,encoding='latin-1').read().split('\n') if ln and not ln.startswith('#') and len(ln.split())>=13]
cfg=json.load(open(sys.argv[1]))
we=open(cfg['we05'],encoding='latin-1',newline='').read()
assert '\r' not in we
lines=we.split('\n')
r4=lightlines(cfg['r4'])
r4extra=[l for l in (lightlines(cfg['r4extra']) if cfg.get('r4extra') else [])]
r4all=r4+r4extra
def near(pos,typ,tol):
    best=None
    for ln in r4all:
        n,t,p=parse(ln)
        if (t==typ or (t in(0,1) and typ in(0,1))) :
            d=math.dist(p,pos)
            if d<=tol and (best is None or d<best[0]): best=(d,ln)
    return best
replace=set(cfg.get('replace',[])); remove=set(cfg.get('remove',[])); tol=cfg.get('tol',0.5)
out=[]; log=[]
addafter=cfg.get('add',{})   # name -> list of R4 lines (by index into r4all, or literal lines)
for ln in lines:
    if ln and not ln.startswith('#') and len(ln.split())>=13:
        n,t,p=parse(ln)
        if n in remove: log.append('removed '+n); continue
        if n=='lmambient' and 'ambient' in cfg:
            f=ln.split(); f[9:12]=cfg['ambient']; new=' '.join(f); out.append(new); log.append('ambient: %s -> %s'%(ln,new)); 
        elif n in replace or cfg.get('replace_all_matched'):
            b=near(p,t,tol)
            if b and (n in replace or cfg.get('replace_all_matched')):
                out.append(b[1]); log.append('%s -> R4 %s (%.2f)'%(n,b[1],b[0]))
            else:
                out.append(ln)
                if n in replace: log.append('NO MATCH for '+n)
        else: out.append(ln)
        for a in addafter.get(n,[]):
            out.append(a); log.append('added after %s: %s'%(n,a))
    elif ln.startswith('#! aid light_map_skylight_') and 'sky' in cfg:
        k=ln.split('=')[0][len('#! aid '):]
        if k in cfg['sky']:
            new='#! aid %s=%s'%(k,cfg['sky'][k]); out.append(new); log.append('sky: %s -> %s'%(ln,new))
        else: out.append(ln)
    else: out.append(ln)
open(cfg['out'],'w',newline='').write('\n'.join(out))
print('\n'.join(log))
