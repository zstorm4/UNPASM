# mend24.sh <seed> <item>...: kind 24 with that item's group first, its lists mended by the search, then the averages (own wl folder: checks run one after the other)
cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; sd=$1; shift
for z in "$@"; do [ -s F$z/we09multi09.wld ] || { py -I - $z <<'P'
import sys,collections; z0=int(sys.argv[1]); B=collections.defaultdict(set)
for l in open('D:/unpasm-source/Output/meshwork/w3m/x/gl_k24.txt'): a,b=map(int,l.split()); B[b].add(a)
s={z0}; q=[z0]
while q:
	x=q.pop()
	for y in B[x]:
		if y not in s: s.add(y); q.append(y)
o=sorted(s)+[z for z in range(312) if z not in s]; open('D:/unpasm-source/Output/meshwork/w3m/x/fr%d'%z0,'w').write('\n'.join('%d 0'%z for z in o)+'\n')
P
py -I py/putord.py C1 we09multi09 24 x/fr$z F$z; }
timeout 60 ./y36/lmtools.exe walkjoin $R F$z data x/wj we09multi09 24 -all -links -charts -runs 3000 -heat 2 -seed $sd -order x/om$z > x/mm$z; py -I py/putord.py F$z we09multi09 24 x/om$z M24_$z; echo "$z: $(tail -1 x/mm$z | cut -c1-90) $(bash work/offs.sh M24_$z | tr '\n' ' ')"; done
