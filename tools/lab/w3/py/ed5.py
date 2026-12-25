p='D:/unpasm-source/Output/meshwork/w3m/py/greedy2.py'; s=open(p).read()
s=s.replace("ALL=1\n","have=[]\n").replace("put(have); os.makedirs","""ks=[k for k,i in kinds]; have=list(ks); put(have); cur=score(); print('all of the sibling',cur,flush=True)
def bad():
	return {l.split('\\t')[3] for l in open('wl/%s/%s.tsv'%(T,w)) if l.split('\\t')[6]=='0'}
import struct
tex=[m.raw[8:24].split(b'\\0')[0].lower().decode('latin1') for s in wldsrc.load(base+'/'+w+'.wld') for m in s.mats]
for rnd in range(3):
	any=False; b=bad()
	for k in sorted(ks,key=lambda k:(tex[k] not in b,k)):
		new=[x for x in have if x!=k] if k in have else have+[k]; put(new); s=score(); ok=s[0]>cur[0] or s[0]==cur[0] and s[1]>cur[1] or (k not in have and s[:2]==cur[:2])
		print(rnd,k,tex[k],'off' if k in have else 'on',s[:2],'KEPT' if ok else '-',flush=True)
		if ok: have=new; cur=s; any=True
	if not any or cur[0]==int(cur[2]) and cur[1]==int(cur[3]): break
put(have); os.makedirs""",1)
open(p,'w').write(s)
