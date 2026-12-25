# mklists.py <o23.out> <norm_r23.tsv> [wide .out files...]: every list an "invert:" line leaves, one row a list (the last line of a list wins)
import sys, re, collections
out = open(sys.argv[1], errors='replace').read().split('\n')
st = {}
for l in open(sys.argv[2]):
	p = l.rstrip('\n').split('\t')
	if len(p) > 1: st[p[0]] = p[1]
rows = collections.OrderedDict()
def part(s, tag):
	# "<tag>: left after N runs (first orders ...): round A of B wrong" / "solved after N runs" / "every round right, X of the output's Y places"
	m = re.search(r'(?:^\s*|; )' + tag + r': (left|solved) after (\d+) runs \(first orders ([^)]*)\): ?(round (\d+) of (\d+) wrong|every round right, (\d+) of the output\'s (\d+) places)?', s)
	if not m: return None
	return dict(res=m.group(1), runs=int(m.group(2)), fo=m.group(3).strip(), rnd=m.group(5), of=m.group(6), pl=m.group(7), opl=m.group(8))
for l in out:
	m = re.match(r'\s*invert: (\S+) cluster at (\d+) \((\d+) tris, (\d+) list, (\d+) strips\):(.*)', l)
	if not m or ' left after ' not in l: continue
	rows[(m.group(1), int(m.group(2)))] = (int(m.group(3)), int(m.group(4)), int(m.group(5)), m.group(6))
wide = {}
for fn in sys.argv[3:]:
	for l in open(fn, errors='replace'):
		m = re.match(r'\s*invert: (\S+) cluster at (\d+) \((\d+) tris, (\d+) list, (\d+) strips\):(.*)', l)
		if not m: continue
		k = (m.group(1), int(m.group(2)), int(m.group(3)))
		s = m.group(6)
		w = re.findall(r'\[wide: (left|solved) after (\d+) runs \(first orders [^\[]*\[furthest first, (\d+) runs: ([^\]]*)\]\): ?(round (\d+) of (\d+) wrong|every round right[^\]]*)?', s)
		tw = 'twins solved' if 'collision triangles exchanged: solved' in s else ''
		if ' left after ' not in s and 'solved after' in s: r = 'solved (%s)' % ('with collision' if 'with collision: solved' in s else 'without')
		elif w: r = '; '.join('wide %s, %s runs%s' % (a, c, (' round %s of %s' % (f, g)) if f else (' ' + e if e else '')) for a, b, c, d, e, f, g in w)
		else: r = 'left (no wide line)'
		if tw: r = tw + '; ' + r
		tk = 'taken' if "StripInvert's order taken" in s else 'not taken'
		wide[k] = r + ' [' + tk + ']'
print('\t'.join('mesh r23 cluster tris list strips kind colldata with_res with_runs with_round with_of wo_res wo_runs wo_round wo_of really_left flags other_searches order_taken twin_group'.split()))
sig = collections.defaultdict(list)
R = []
for (mesh, cl), (nt, nl, ns, s) in rows.items():
	w = part(s, 'with collision'); o = part(s, 'without')
	coll = 'with' if 'with collision:' in s else 'without'
	kind = 'all-list' if ns == 0 else ('all-strips' if nl == 0 else ('mostly list' if nl * 2 >= nt else 'mostly strips'))
	fl = []
	for pat, nm in ((r'(\d+) list faces of more cache hits', 'morehits%s'), (r'(\d+) hidden swap faces read', 'hidread%s'), (r'(\d+) hidden swap faces learnt', 'hidlearnt%s'), (r'late start', 'latestart'), (r'repeats apart', 'repeats'), (r'from a sweep order', 'sweep'), (r'(\d+) faces not from their collision corner', 'offcorner%s')):
		q = re.search(pat, s)
		if q: fl.append(nm % q.groups() if q.groups() else nm)
	oth = re.search(r'\[the other searches: ([^;\]]*)', s); tk = "StripInvert's order taken" in s
	wsol = w and w['res'] == 'solved'; osol = o and o['res'] == 'solved'
	# really left = no search gave retail's strips with the collision order where there is collision data...
	if coll == 'with': really = 'collision order only' if osol and not wsol else ('yes' if not wsol else 'no')
	else: really = 'yes' if not osol else 'no'
	if 'latestart' in fl and tk: really = 'late start (order taken)'
	f = lambda d, k: '' if not d or d[k] is None else str(d[k])
	rr = lambda d: '' if not d else ('every round right %s/%s places' % (d['pl'], d['opl']) if d['pl'] else d['res'])
	key = (nt, nl, ns, s.split('[the other')[0].split('[')[0][:160])
	sig[key].append(mesh + ' ' + str(cl))
	R.append([mesh, st.get(mesh, '?'), cl, nt, nl, ns, kind, coll, rr(w), f(w, 'runs'), f(w, 'rnd'), f(w, 'of'), rr(o), f(o, 'runs'), f(o, 'rnd'), f(o, 'of'), really, ' '.join(fl), oth.group(1) if oth else '', 'yes' if tk else 'no', key])
gid = {}
for k, v in sig.items():
	if len(v) > 1: gid[k] = v[0]
for r in R:
	k = r[-1]; r[-1] = gid.get(k, '')
	print('\t'.join(map(str, r)))
import json; json.dump({('%s %d %d' % k): v for k, v in wide.items()}, open('wide.json', 'w'), indent=0)
