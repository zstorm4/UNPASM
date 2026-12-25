import subprocess,os
os.chdir('D:/unpasm-source/Output/meshwork/a3w/src')
for f in ('src/core/XbWorld.cs','src/lmtools/LightPack.cs','src/core/KindOrder.cs','src/lmtools/WorldKinds.cs','src/lmtools/Program.cs','src/core/Decompile.cs'):
	h=subprocess.run(['git','show','HEAD:'+f],capture_output=True).stdout;n=open(f,'rb').read()
	bom=h.startswith(b'\xef\xbb\xbf');cr=h.count(b'\r\n')>h.count(b'\n')/2 if h else True
	m=n.replace(b'\r\n',b'\n').lstrip(b'\xef\xbb\xbf')
	if cr: m=m.replace(b'\n',b'\r\n')
	if bom: m=b'\xef\xbb\xbf'+m
	if m!=n: open(f,'wb').write(m)
	print(f,bom,cr,m!=n)
