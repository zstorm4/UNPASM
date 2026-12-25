p='D:/unpasm-source/Output/meshwork/w4n/py/sibput.py'; s=open(p).read()
i=s.index("		if mi in CH: H="); j=s.index("		if mi in CH or VERB")
s=s[:i]+'''		# (as blocks, in the order given, or by where the middle of each stands now; "i": gone together by place as above)
		opt=CH.get(mi,'m'); pl='a'
		if opt[-1] in 'aes' and len(opt)>1: pl=opt[-1]; opt=opt[:-1]
		if opt!='i':
			bo=sorted(ch,key=lambda k:sorted(ch[k])[len(ch[k])//2]) if opt=='m' else [int(z) for z in opt.split(',')]
			H=[(bo.index(h[1]) if h[1] in bo else 99,h[2],h[2],h[3]) for h in H]
		if pl!='a': un=[z for z,r in enumerate(rank) if r is None]; tail={None:un} if pl=='s' else {'end':un}
'''+s[j:]
s=s.replace("new+=tail.get(h[3],[])\n","new+=tail.get(h[3],[])\n		new+=tail.get('end',[])\n",1)
s=s.replace("CH={int(q.split(':')[0]):[int(z) for z in q.split(':')[1].split(',')] for q in","CH={int(q.split(':')[0]):q.split(':')[1] for q in",1)
open(p,'w').write(s)
