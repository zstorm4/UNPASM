# folders whose kind 0 stands in another order
import sys,glob,hashlib; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc,os
S={}
for f in sorted(glob.glob('*/we09multi09.wld'),key=os.path.getmtime,reverse=True):
	d=os.path.dirname(f).replace('\\','/')
	if d.startswith(('wh','rf','wk','wl')): continue
	try: s=wldsrc.load(f)[0]
	except Exception: continue
	t=s.mats[0]
	if t.num!=2666*3: continue
	h=hashlib.md5(repr([(s.pos[i],s.uv[i]) for i in s.ix[t.first:t.first+t.num]]).encode()).hexdigest()
	S.setdefault(h,[]).append(d)
print(len(S)); print(' '.join(v[0] for v in S.values()))
