# artdist.py <art.ape> <ours.ape> <art seg> <art mtl> <our seg> <our mtl> <diag .out> <tris> [label]
# The art's order of one display list against the search's orders (invlast dumps of UNPASM_INVLAST=1 UNPASM_LISTDUMP=1):
# faces out of place, the fewest single moves (n - longest common run), which faces bring vertices in differently, start corners.
# Faces are numbered as the search numbers them: the compiled list's faces, then the strips' faces = their places in our .ape
# (a list the search left is written in that order; checked below by the vertices).
import struct, sys, re, collections, bisect
exec(open('D:/unpasm-source/Output/meshwork/a2/art/ord.py').read().split('A = rd(')[0])
art, ours, asg, amt, osg, omt, diag, ntris = sys.argv[1:9]; asg, amt, osg, omt, ntris = map(int, (asg, amt, osg, omt, ntris))
lab = sys.argv[9] if len(sys.argv) > 9 else ours.split('/')[-1]
a = [x for x in rd(art) if x[0] == asg and x[2] == amt][0]; b = [x for x in rd(ours) if x[0] == osg and x[2] == omt][0]
T = [tuple(map(key, t)) for t in a[3]]; U = [tuple(map(key, t)) for t in b[3]]
pos = collections.defaultdict(list)
for q, t in enumerate(U): pos[can(t)].append(q)
A = []; turn = {}
for t in T:
	p = pos[can(t)].pop(0); r = [r for r in range(3) if U[p][r:]+U[p][:r] == t][0]; A.append(p); turn[p] = r
n = len(A)
# the diag file: the list's faces (VB numbers), then the orders
L = open(diag, errors='replace').read().split('\n'); F = None; orders = []; cur = None; NL = 0; coll = {}
for i, l in enumerate(L):
	m = re.match(r'  listdump: (\d+) list faces, (\d+) strips: (.*) \|\| (.*)', l)
	if m:
		lf = m.group(3).split(); G = []; cl = {}
		for k, x in enumerate(lf):
			G.append(tuple(int(v) for v in x.split('[')[0].split(',')))
			if '[' in x: cl[k] = x.split('[')[1].rstrip(']')
		nl = len(G)
		for st in m.group(4).split(' | '):
			s = [int(v) for v in st.split(',') if v.strip() != '']
			for k in range(len(s) - 2):
				t = (s[k], s[k+1], s[k+2])
				if len(set(t)) < 3: continue
				G.append(t if k % 2 == 0 else (t[1], t[0], t[2]))
		cur = len(G) == ntris
		if cur and F is None: F = G; NL = nl; coll = cl
		continue
	m = re.match(r'    invlast: order: (.*)', l)
	if m and cur:
		o = [int(x) for x in m.group(1).split()]
		rw = None
		for l2 in L[i+1:i+400]:
			w = re.match(r'    invlast: round (\d+) WRONG', l2)
			if w: rw = int(w.group(1)); break
			if l2.startswith('    invlast: order') or l2.startswith('  '+'invert:') or l2.startswith('  listdump'): break
		if len(o) == n: orders.append((o, rw))
if F is None: print('no listdump of', ntris, 'faces in', diag); sys.exit(1)
# check: place in our .ape = the search's face number (same vertex <-> same position/uv key)
vk = {}; bad = 0
for f in range(n):
	c = sorted(F[f]); 
	ks = sorted(set(U[f]))
	# a face's VB numbers and keys must pair up consistently in some turn
	ok = False
	for r in range(3):
		if all(vk.get(F[f][k], U[f][(k+r)%3]) == U[f][(k+r)%3] for k in range(3)):
			for k in range(3): vk.setdefault(F[f][k], U[f][(k+r)%3])
			ok = True; break
	if not ok: bad += 1
print('== %s: %d faces (%d list, %d strip faces), %d with a collision triangle; place = face number check: %d faces do not fit' % (lab, n, NL, n - NL, len(coll), bad))
def lis(seq):
	# longest rising run (not contiguous) and its members
	tails = []; idx = []; prev = [-1] * len(seq)
	for i, x in enumerate(seq):
		j = bisect.bisect_left(tails, x)
		if j == len(tails): tails.append(x); idx.append(i)
		else: tails[j] = x; idx[j] = i
		prev[i] = idx[j-1] if j else -1
	out = []; i = idx[-1] if idx else -1
	while i >= 0: out.append(i); i = prev[i]
	return set(out)
def intro(order):
	seen = {}; br = {}
	for q, f in enumerate(order):
		k = 0
		for v in F[f]:
			if v not in seen: seen[v] = f; k += 1
		br[f] = k
	return seen, br
iA, bA = intro(A); pA = {f: q for q, f in enumerate(A)}
print('   art order: faces turned from the compiled start corner %d (list faces %d, strip faces %d; of them with a collision triangle %d); faces bringing 0/1/2/3 vertices in: %s' % (
	sum(1 for f in A if turn[f]), sum(1 for f in A if turn[f] and f < NL), sum(1 for f in A if turn[f] and f >= NL), sum(1 for f in A if turn[f] and f in coll),
	' '.join(str(sum(1 for f in A if bA[f] == k)) for k in range(4))))
# where the art's turned faces put the new vertex
res = []
for no, (o, rw) in enumerate(orders):
	pO = {f: q for q, f in enumerate(o)}; iO, bO = intro(o)
	seq = [pA[f] for f in o]; keep = lis(seq); mov = [o[i] for i in range(n) if i not in keep]
	out = sum(1 for f in o if pA[f] != pO[f])
	nb = sum(1 for q in range(1, n) if pA[o[q]] == 0 or A[pA[o[q]] - 1] != o[q-1])
	dv = [v for v in iA if iA[v] != iO.get(v)]; df = sorted(set(f for f in range(n) if bA[f] != bO[f]))
	m0 = [f for f in mov if bA[f] == 0]; far = [f for f in mov if abs(pA[f] - pO[f]) > 8]
	print('   order %d (wrong round %s): not at the art place %d; not after their art neighbour %d; fewest single moves %d (of them %d bring no vertex in in the art, %d list / %d strip faces, %d go further than 8 places); vertices brought in by another face %d; faces bringing another count in %d' % (
		no, rw, out, nb, len(mov), len(m0), sum(1 for f in mov if f < NL), sum(1 for f in mov if f >= NL), len(far), len(dv), len(df)))
	res.append((len(mov), no, mov, dv, df, pO, bO, iO))
if res:
	res.sort(); k, no, mov, dv, df, pO, bO, iO = res[0]
	print('   nearest = order %d. Faces to move (face: our place -> art place, brings ours/art, L list S strip):' % no)
	print('     ' + ' '.join('%d:%d>%d,%d/%d%s' % (f, pO[f], pA[f], bO[f], bA[f], 'L' if f < NL else 'S') for f in sorted(mov, key=lambda f: pA[f])))
	print('   vertices with another introducer (vertex: our face > art face): ' + ' '.join('%d:%d>%d' % (v, iO[v], iA[v]) for v in sorted(dv)[:80]))
	# pairs: the two faces of a quad exchanging the introduction
	sw = collections.Counter()
	for v in dv:
		x, y = iO[v], iA[v]
		sw['adjacent in ours' if abs(pO[x] - pO[y]) == 1 else 'apart %s' % ('<=8' if abs(pO[x] - pO[y]) <= 8 else '>8')] += 1
	print('   the two introducers of such a vertex in our order: ' + ', '.join('%s %d' % kv for kv in sw.items()))
print('   art order (face:turn): ' + ' '.join('%d:%d' % (f, turn[f]) for f in A))
