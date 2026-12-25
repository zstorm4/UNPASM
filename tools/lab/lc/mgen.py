# mgen.py <sim dir> : mg.csv for the world's see-through textures from LC/Local (pass = 1 - alpha); textures pasm's search does not find keep their old rows
import sys,objlist
d=sys.argv[1]; S={'1','2','5','7','8','10','12','16','29','30'}; T=set()
for l in open(d+'/walkx.csv').read().split('\n')[1:]:
	f=l.split(',')
	if len(f)>7 and f[6] in S: T.add(f[3])
old={}
for l in open(d+'/obj.csv.masks.csv').read().split('\n')[1:]:
	f=l.split(',')
	if len(f)>4 and f[1].startswith('vol'): old.setdefault(f[1].split(' ')[1],f[2:5])
o=open(d+'/mg.csv','w'); o.write('grp,name,mR,mG,mB\n')
for t in sorted(T):
	p=objlist.passof(t)
	if p is None:
		if t in old: o.write('0,vol00:000 %s,%s\n'%(t,','.join(old[t])))
	elif p>0: o.write('0,vol00:000 %s,%r,%r,%r\n'%(t,p,p,p))
