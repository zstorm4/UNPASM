# culp.sh <dir> <world>: the first charts off retail's place by volume
cd /d/unpasm-source/Output/meshwork/w4n; ./b1/lmtools.exe lmpack wl/$1/$2.wld -check ../../../Original_Sources/retailxbox.mst $2 -out x/c.csv > /dev/null; py -I - $1 $2 <<'P'
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
S=wldsrc.load('wl/%s/%s.wld'%tuple(sys.argv[1:3])); n={}; seen={}
for l in open('x/c.csv').read().splitlines()[1:]:
	q=l.split(','); v=q[0]; uv=[float(z) for z in q[6:12]]; mt=[float(z) if z else -99 for z in q[12:18]]; d=max(abs(a-b) for a,b in zip(uv,mt))
	if d<.6: seen[v]=seen.get(v,0)+1; continue
	n[v]=n.get(v,0)+1
	if n[v]<=6: s=S[int(q[1])]; m=s.mats[int(q[2])]; print('vol',v,'after',seen.get(v,0),'chart',q[5],'mat',q[2],m.raw[8:24].split(b'\0')[0].decode(),'tri',q[3],'ours',[round(x) for x in uv[:2]],'retail',[round(x) for x in mt[:2]],'span',round(max(uv[::2])-min(uv[::2])),round(max(uv[1::2])-min(uv[1::2])),'retail span',round(max(mt[::2])-min(mt[::2])),round(max(mt[1::2])-min(mt[1::2])))
print(n)
P
