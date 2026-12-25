# mtlorder.py <list> <rawdir>: meshes where, in a segment, a material with a higher index starts lower in the VB than one with a lower index
import sys, subprocess, re, collections
names=[l.split()[0] for l in open(sys.argv[1]) if l.strip()]
d=sys.argv[2]; hit=[]
for n in names:
    out=subprocess.run(['./b70/lmtools.exe','clusterdump','%s/%s.ape'%(d,n)],capture_output=True,text=True).stdout
    segs=collections.defaultdict(list)
    for m in re.finditer(r'mtl (\d+) seg (\d+) LOD (\d+) part (\d+) VB (\d+) .*?vertices (\d+)\.\.(\d+)',out):
        mt,s,lod,part,vb,lo,hi=map(int,m.groups()); segs[(s,vb)].append((mt,lod,lo,hi))
    bad=[]
    for (s,vb),L in segs.items():
        for i in range(len(L)):
            for j in range(i+1,len(L)):
                if L[j][0]>L[i][0] and L[j][2]<L[i][2] and L[j][3]<L[i][2]: bad.append((s,vb,L[i],L[j]))
    if bad: hit.append(n); print(n,len(bad),bad[:2])
print(len(hit),'of',len(names))
