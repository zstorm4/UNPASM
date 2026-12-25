# cls8.py <out files>: per list (first invlast dump after its listdump = the first search's last order): the wrong round, what it
# committed, what the compiled list wants next (the lowest list face no round before committed: the list is the short strips in
# commit order), and how the wanted face stands among the round's experiments.  Tab-separated: mesh cluster class detail
import sys, re
def faces(s): return [[int(x) for x in g.split() if not x.startswith('*')] for g in re.findall(r'\[([^\]]*)\]', s)]
for fn in sys.argv[1:]:
	L = open(fn, errors='replace').read().split('\n'); i = 0
	while i < len(L):
		m = re.match(r'  listdump: (\d+) list faces, (\d+) strips', L[i])
		if not m: i += 1; continue
		NL = int(m.group(1)); nS = int(m.group(2))
		j = i + 1; done = set(); wrong = None; exps = []; norders = 0; nright = 0
		while j < len(L) and not L[j].startswith('  listdump') and not L[j].startswith('  invert:'):
			if L[j].startswith('    invlast: order'): norders += 1
			if norders == 1:
				w = re.match(r'    invlast: round (\d+)( WRONG)?: reset ([-\d,]+): (.*)', L[j])
				if w:
					if w.group(2): wrong = (int(w.group(1)), w.group(3), w.group(4))
					elif wrong is None:
						nright += 1
						for g in faces(w.group(4)): done.update(g)
				e = re.match(r'    invlast:   exp (\d+) \(([\d.]+)\): (.*)', L[j])
				if e and wrong is not None: exps.append((float(e.group(2)), int(e.group(1)), faces(e.group(3))))
			j += 1
		k = j
		while k < len(L) and not L[k].startswith('  invert:'): k += 1
		mm = re.match(r'  invert: (\S+) cluster at (\d+) \((\d+) tris', L[k]) if k < len(L) else None
		i = k + 1
		if not mm: continue
		if not wrong: print('%s\t%s\t-\tno wrong round in the dump (%d orders)' % (mm.group(1), mm.group(2), norders)); continue
		C = faces(wrong[2]); cf = [f for g in C for f in g]
		samples = [int(x) for x in wrong[1].split(',') if int(x) >= 0]
		vmax = max(v for v, n, g in exps) if exps else 0
		cv = max([v for v, n, g in exps if g == C], default=-1)
		ntie = len(set(tuple(tuple(x) for x in g) for v, n, g in exps if v == vmax))
		allone = all(v <= 1 for v, n, g in exps)
		strip = any(f >= NL for f in cf)
		lf = [f for f in cf if f < NL]
		# (the list faces the compiled list has before the committed ones that no round has committed: one of them was wanted first)
		W = [f for f in range(min(lf) if lf else NL) if f not in done]
		want = W[0] if W else -1
		wexp = [(v, n, g, g[0][0]) for v, n, g in exps if g and g[0] and g[0][0] in W]
		wany = [(v, n, g) for v, n, g in exps if any(f in x for x in g for f in W)]
		if strip and len(cf) >= 8:
			same = [g for v, n, g in exps if v == vmax and sorted(f for x in g for f in x) == sorted(cf) and g != C]
			cls = 'B strip tie: direction' if same else ('B strip tie: start' if ntie > 1 else 'B strip, no tie')
		elif not W:
			inside = [f for f in lf[1:] if f < lf[0]]
			if inside: cls = 'A list part the other way: [b a] for [a b]'
			else: cls = 'C first face right, the run after it or its time differs'
		elif wexp:
			bv, bn, bg, bf = max(wexp, key=lambda x: (x[0], -x[1])); want = bf
			cls = 'T tie: wanted face a later sample' if bv >= cv else 'V wanted face worth less (%g against %g)' % (bv, cv)
		elif wany: cls = 'V wanted face only inside another run (%g against %g)' % (max(v for v, n, g in wany), cv)
		else: cls = 'P no wanted face at a reset point'
		if allone: cls += '; tail of singles'
		wpos = samples.index(want) if want in samples else -1
		print('%s\t%s\t%s\tround %d (%d right before); committed %s worth %g; wants face %d (sample %s of %d); best worth %g, %d different best; %s' % (
			mm.group(1), mm.group(2), cls, wrong[0], nright, wrong[2][:60], cv, want, wpos if wpos >= 0 else 'none', len(samples), vmax, ntie, 'strip faces' if strip else 'list faces only'))
