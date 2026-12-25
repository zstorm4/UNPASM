p='D:/unpasm-source/Output/meshwork/w4n/py/sibput3.py'; s=open(p).read()
s=s.replace("def okey(r):","""# (a part of an object that was moved, not copied: numbers the object has nowhere else are its own still)
inpl={g_[0] for x in tris(a) for g_ in find(x[0],x[4])}; own=collections.defaultdict(set); MOVED=set()
for id_,(c_,i_,r_) in CL.items(): own[c_].add(i_)
for c_ in sorted(own,key=lambda c:-len(own[c])):
	if not own[c_]&inpl: MOVED.add(c_); inpl|=own[c_]
if 'VERB' in os.environ: print('copies that are the object itself, moved:',sorted(MOVED),file=sys.stderr)
def okey(r):""",1).replace("(POS.get(r[2],100000+r[2]) if len(r)>2 else","(POS.get(r[2],100000+r[2]) if len(r)>2 and r[2] not in MOVED else")
open(p,'w').write(s)
