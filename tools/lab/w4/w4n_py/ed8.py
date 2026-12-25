p='D:/unpasm-source/Output/meshwork/w4n/py/greedy3.py'; s=open(p).read()
i=s.index("	b=subprocess.run([X,'lmpack'"); j=s.index("def put(")
s=s[:i]+'''	c='wl/%s/%s.csv'%(T,w); b=subprocess.run([X,'lmpack','wl/%s/%s.wld'%(T,w),'-check',R,w,'-out',c],capture_output=True,text=True).stdout; n=re.search(r'all volumes: (\\d+) of (\\d+)',b)
	# (how far each volume's charts go right, in the order they are laid; and whose the first wrong one is)
	global culp; culp=set(); pre=0; stop={}; tx=None
	for l in open(c).read().splitlines()[1:]:
		q=l.split(','); v=q[0]
		if v in stop: continue
		uv=[float(z) for z in q[6:12]]; mt=[float(z) if z else -99 for z in q[12:18]]
		if max(abs(x-y) for x,y in zip(uv,mt))<.6: pre+=1
		else: stop[v]=(int(q[1]),int(q[2]))
	if stop:
		S=wldsrc.load('wl/%s/%s.wld'%(T,w)); culp={S[a].mats[m].raw[8:24].split(b'\\0')[0].lower().decode('latin1') for a,m in stop.values()}
	return int(m[2]),pre,int(m[1]),int(n[2]),int(n[1])
'''+s[j:]
s=s.replace("""def bad(): return {l""","""def bad(): return culp|{l""")
s=s.replace("	for k in sorted(ks,key=lambda k:(tex[k] not in b,k)):\n","	for k in [k for k in ks if tex[k] in b]+[k for k in ks if tex[k] not in b]:\n		if tex[k] not in b: continue\n")
s=s.replace("			if tex[k] in b or cur[1]<cur[3]: continue\n			break\n","			if tex[k] not in b: break\n")
open(p,'w').write(s)
