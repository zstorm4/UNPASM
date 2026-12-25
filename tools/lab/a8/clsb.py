# clsb.py <out files>: class B lists (a real strip committed that is not a compiled strip): among the wrong round's experiments of the
# best worth, which run the strip's faces in the compiled direction (strip faces are numbered along the compiled strips, so rising
# numbers), and from which sample they start: the committed one's own sample (then only the start face's turn or the experiments'
# order tells them apart) or another (then it is which face the reset point meets).  One line a list (first dump).
import sys, re
def faces(s): return [[int(x) for x in g.split() if not x.startswith('*')] for g in re.findall(r'\[([^\]]*)\]', s)]
def rising(g, NL):
	f = [x for s in g for x in s if x >= NL]
	up = sum(1 for a, b in zip(f, f[1:]) if b == a + 1); dn = sum(1 for a, b in zip(f, f[1:]) if b == a - 1)
	return 'up' if up > dn else 'down' if dn > up else '-'
for fn in sys.argv[1:]:
	L = open(fn, errors='replace').read().split('\n'); i = 0
	while i < len(L):
		m = re.match(r'  listdump: (\d+) list faces, (\d+) strips', L[i])
		if not m: i += 1; continue
		NL = int(m.group(1)); j = i + 1; wrong = None; exps = []; no = 0
		while j < len(L) and not L[j].startswith('  listdump') and not L[j].startswith('  invert:'):
			if L[j].startswith('    invlast: order'): no += 1
			if no == 1:
				w = re.match(r'    invlast: round (\d+) WRONG: reset ([-\d,]+): (.*)', L[j])
				if w: wrong = (int(w.group(1)), [int(x) for x in w.group(2).split(',')], faces(w.group(3)))
				e = re.match(r'    invlast:   exp (\d+) \(([\d.]+)\): (.*)', L[j])
				if e and wrong: exps.append((float(e.group(2)), int(e.group(1)), faces(e.group(3))))
			j += 1
		k = j
		while k < len(L) and not L[k].startswith('  invert:'): k += 1
		mm = re.match(r'  invert: (\S+) cluster at (\d+) \((\d+) tris', L[k]) if k < len(L) else None
		i = k + 1
		if not mm or not wrong or not exps: continue
		C = wrong[2]; cf = [f for g in C for f in g]
		if not (any(f >= NL for f in cf) and len(cf) >= 8): continue
		vmax = max(v for v, n, g in exps); cn = min([n for v, n, g in exps if g == C], default=-1)
		best = [(n, g) for v, n, g in exps if v == vmax]
		same = [(n, g) for n, g in best if sorted(f for s in g for f in s) == sorted(cf)]
		cd = rising(C, NL)
		other = [(n, g) for n, g in same if rising(g, NL) != cd]
		where = 'none' if not other else ('same sample %d (exp %d of its 6, committed exp %d)' % (other[0][0] // 6, other[0][0] % 6, cn % 6) if other[0][0] // 6 == cn // 6 else 'sample %d (committed from sample %d)' % (other[0][0] // 6, cn // 6))
		sf = wrong[1][cn // 6] if cn >= 0 and cn // 6 < len(wrong[1]) else -1
		print('%s\t%s\tround %d: committed %d faces running %s (compiled = up), exp %d from sample %d = face %d (%s face); same faces the other way: %s' % (mm.group(1), mm.group(2), wrong[0], len(cf), cd, cn, cn // 6, sf, 'list' if 0 <= sf < NL else 'strip', where))
