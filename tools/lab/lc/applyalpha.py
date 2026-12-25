# applyalpha.py <list.tsv> [skip texture,...] : writes the list's values into LC/Local's TGAs (the simulator's own copy; the originals kept in Local_orig)
import sys,os,shutil
P={}
for r,d,fs in os.walk('Local/TGA'):
	for x in fs: P.setdefault(x.lower(),os.path.join(r,x))
sk=set((sys.argv[2] if len(sys.argv)>2 else '').split(',')); n=0
for l in open(sys.argv[1]).read().split('\n')[1:]:
	f=l.split('\t')
	if len(f)<5 or f[1] in sk: continue
	p=P[f[1]+'.tga']; b=os.path.join('Local_orig',f[1]+'.tga')
	if not os.path.exists(b): shutil.copy2(p,b)
	t=bytearray(open(p,'rb').read()); W,H=t[12]|t[13]<<8,t[14]|t[15]<<8; o=18+t[0]+(0 if t[17]&0x20 else (H-1)*W*4); assert t[16]==32; t[o+3]=int(f[4]); open(p,'wb').write(t); n+=1
print('set',n)
