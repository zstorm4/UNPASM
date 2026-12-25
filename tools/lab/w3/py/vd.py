# vd.py <mst> <world> <volume>: vertices one master has and the other has not, red green blue left out
import subprocess,re,sys,collections
a=subprocess.run(['D:/unpasm-source/Output/meshwork/w3m/y40/lmtools.exe','vertdiff','D:/unpasm-source/Original_Sources/retailxbox.mst']+sys.argv[1:4],capture_output=True,text=True).stdout
A=collections.Counter(),collections.Counter(); n=0
for l in a.splitlines():
	if l.startswith('VB'): print(l); n=l; continue
	m=re.match(r'\s+(first|other|second|our\w*)\s+(\d+)x ARGB=(\d+)(.*)',l)
	if not m: print(l[:150]); continue
	A[m[1]!='first'][(n.split(':')[0],int(m[3])>>24,m[4])]+=int(m[2])
for i,nm in ((0,'retail'),(1,'ours')):
	for k,c in (A[i]-A[1-i]).items(): print(nm,c,k[0],'a%d'%k[1],k[2][:230])
