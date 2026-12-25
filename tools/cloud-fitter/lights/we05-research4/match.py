import sys, math, re
def lights(path):
    out=[]
    for ln in open(path, encoding='latin-1'):
        ln=ln.rstrip('\n')
        if not ln or ln.startswith('#'): continue
        f=ln.split()
        if len(f)<13: continue
        try:
            t=int(f[1]); v=[float(x) for x in f[2:13]]
        except: continue
        d=dict(name=f[0],type=t,pos=v[0:3],dir=v[3:6],r=v[6],col=v[7:10],I=v[10],line=ln)
        if t==0 and len(f)>=15: d['cone']=(float(f[13]),float(f[14]))
        out.append(d)
    return out
def effr(r): return r if 1.0/(r*r)>0.00001 else 500.0
def power(l):  # colour x intensity x effective radius (x20 spot)
    a=effr(l['r'])*(20 if l['type']==0 else 1) if l['type'] in (0,1) else 1
    return [c*l['I']*a for c in l['col']]
we=lights(sys.argv[1]); r4=lights(sys.argv[2])
extra=lights(sys.argv[3]) if len(sys.argv)>3 else []
r4all=r4+extra
used={}
print("we05 light | type | nearest R4 light | dist | type | eff-radius we05/R4 | power ratio r/g/b (we05/R4)")
rows=[]
for l in we:
    if l['type']==3: 
        rows.append((l['name'],'ambient',None)); continue
    best=None
    for j,m in enumerate(r4all):
        if m['type']!=l['type'] and not (l['type']in(0,1) and m['type']in(0,1)): continue
        d=math.dist(l['pos'],m['pos'])
        if best is None or d<best[0]: best=(d,j)
    d,j=best; m=r4all[j]
    pw,pm=power(l),power(m)
    ratio=[ (a/b if b else float('nan')) for a,b in zip(pw,pm)]
    print("%-10s %d  %-18s %7.2f  %d  %6.1f/%6.1f  %s %s" % (l['name'],l['type'],m['name'][:18]+('#%d'%j),d,m['type'],effr(l['r']),effr(m['r']),
          ' '.join('%.3f'%x for x in ratio), ('dir dot %.4f'%sum(a*b for a,b in zip(l['dir'],m['dir'])) if l['type']==0 and m['type']==0 else '')))
    used.setdefault(j,[]).append((l['name'],d))
print()
print("R4 lights with no we05 light within 3 units:")
for j,m in enumerate(r4all):
    near=min(math.dist(m['pos'],l['pos']) for l in we if l['type']!=3)
    if near>3: print("  #%d %-18s %d (%.1f %.1f %.1f) r %.1f I %.2f  nearest we05 %.1f" % (j,m['name'],m['type'],*m['pos'],m['r'],m['I'],near))
