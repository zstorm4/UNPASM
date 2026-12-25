# vobj.py <lights>...: placed-object corners per placement: capped |ours-retail| sum and equal count
import sys,subprocess,re,collections
A='/home/user/work/we05m/agentB'
pos={}
for l in open(A+'/sim/objn.csv'):
    w=l.split(','); pos[(round(float(w[1]),2),round(float(w[2]),2),round(float(w[3]),2))]=w[0]
tot=collections.Counter(pos.values())
for f in sys.argv[1:]:
    r=subprocess.run(['./vres','../scene.bin',f,'../base/we05multi05.aid','../ret','objn.csv','5000'],cwd=A+'/sim',capture_output=True,text=True).stdout
    S=collections.Counter(); N=collections.Counter()
    for l in r.splitlines():
        m=re.match(r'\s*(-?[\d.]+)\s+(-?[\d.]+)\s+(-?[\d.]+) n .*ours +(\d+) +(\d+) +(\d+) retail +(\d+) +(\d+) +(\d+)',l)
        if not m: continue
        p=tuple(round(float(x),2) for x in m.groups()[:3]); v=list(map(int,m.groups()[3:]))
        k=pos.get(p,'?'); S[k]+=min(30,sum(abs(v[i]-v[i+3]) for i in range(3))); N[k]+=1
    print(f.split('/')[-1],' '.join('%s:%d/%d'%(k,S[k],tot[k]-N[k]) for k in sorted(tot)))
