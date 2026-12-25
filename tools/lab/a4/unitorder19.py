import re, sys, os, glob, collections
D = sys.argv[1]
rx = re.compile(r'\s*mtl (\d+) seg (\d+) LOD (\d+) part (\d+) VB (\d+) list at \d+: .*vertices (\d+)\.\.(\d+)')
def load(p):
	S = collections.defaultdict(dict)
	for l in open(p, encoding='utf-8', errors='replace'):
		m = rx.match(l)
		if not m: continue
		mt, sg, lod, pt, vb, a, b = map(int, m.groups())
		k = (sg, vb); u = (mt, lod); S[k][u] = min(a, S[k].get(u, 1 << 30))
	return {k: [u for u, a in sorted(v.items(), key=lambda x: x[1])] for k, v in S.items() if len(v) > 1}
st = dict(l.rstrip('\n').split('\t')[:2] for l in open('../norm_r19.tsv'))
c = collections.Counter()
for p in sorted(glob.glob(os.path.join(D, 'r_*.txt'))):
	n = os.path.basename(p)[2:-4]; q = os.path.join(D, 'o_' + n + '.txt')
	if not os.path.exists(q) or os.path.getsize(q) == 0: continue
	R = load(p); O = load(q)
	for k in R:
		if R[k] == O.get(k): continue
		# same material order, other LOD-unit order?
		mo = lambda L: [m for i, (m, l) in enumerate(L) if m not in [x[0] for x in L[:i]]]
		kind = ('seg0 ' if k[0] == 0 else 'later ') + ('lod-units only' if mo(R[k]) == mo(O.get(k, [])) else 'materials')
		c[kind] += 1
		if k[0] == 0 or kind.endswith('only'): print(n, st.get(n), k, kind, R[k], O.get(k))
print(c)
