# chains.py <in> <kind> <out> <block>...: rows for walkjoin -chain: each block's items in the sibling's order, less those the lists' links go against
import sys,subprocess,re,collections; W='D:/unpasm-source/Output/meshwork/w3m/'
d,k,out=sys.argv[1:4]; rows=[]; import os; os.chdir(W)
for b in sys.argv[4:]:
	subprocess.run([sys.executable,'-I','py/eqord.py',d,k,b,'x/eqc']); L=open('x/eqc').read().split(); n0=len(L)
	while True:
		open('x/eqc','w').write(' '.join(L)); a=subprocess.run([W+'y33/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj','we09multi09',k,'-all','-links','-charts','-lord','x/eqc'],capture_output=True,text=True).stdout
		C=collections.Counter(z for m in re.finditer(r'against (\d+) before (\d+)',a) for z in m.groups()); E=[m.groups() for m in re.finditer(r'against (\d+) before (\d+)',a)]
		if not E: break
		while E: z=C.most_common(1)[0][0]; L.remove(z); E=[e for e in E if z not in e]; C=collections.Counter(q for e in E for q in e)
	print(b,n0,'->',len(L)); rows.append(' '.join(L))
open(out,'w').write('\n'.join(rows))
