# offs.sh <folder> [world]: lists right, averages and volumes off, from the pieces (15 s)
cd /d/unpasm-source/Output/meshwork/w3m; w=${2:-we09multi09}; R=D:/unpasm-source/Original_Sources/retailxbox.mst; mkdir -p wl/$1; cp d7/$w.aid wl/$1/; ./y29/lmtools.exe walklists $R $1 wl/$1 $w -wld | grep -o "[0-9]* lists: [0-9]* drawn"; ./b1/lmtools.exe lmjoint $R wl/$1 $w -offs > x/offs.txt 2>&1; grep "  off" x/offs.txt | tr '\n' ';'; echo; grep segments x/offs.txt > x/seg; py -I - <<'P'
import re,struct
b=lambda x:struct.unpack('<i',struct.pack('<f',float(x)))[0]
for m in re.finditer(r'mesh (\d+) \((\S+) (\S+) (\S+) for (\S+) (\S+) (\S+)\)',open('x/seg').read()):
	d=[b(m[i])-b(m[i+3]) for i in(2,3,4)]
	if max(map(abs,d))<5000: print('volume',m[1],d)
P
