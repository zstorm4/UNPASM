# mktsv.py: lists_o23.tsv = lists_base.tsv (mklists.py over o23.out) + the class of each list's wrong round (cls8.py over the invlast
# dumps: a8\w, a8\d, a1\t10) + what the searches since o23 do with it (agent 2's w141a.out, a8\w\*.out: WideSearch on the list alone)
# + the classes in the agents' notes
import glob, subprocess, sys, json, re, collections
B = [l.rstrip('\n').split('\t') for l in open('lists_base.tsv')]
hdr = [r for r in B if r[0] == 'mesh'][0]; B = [r for r in B if r[0] != 'mesh']
cls = {}
for pat in ('../a1/t10/*.out', 'd/*.out', 'w/*.out', 's/*.out'):
	fs = sorted(glob.glob(pat))
	if not fs: continue
	for l in subprocess.run([sys.executable, '-I', 'cls8.py'] + fs, capture_output=True, text=True).stdout.split('\n'):
		p = l.split('\t')
		if len(p) == 4 and p[2] != '-' and (p[0], p[1], pat) not in cls: cls[(p[0], p[1])] = (p[2], p[3], pat.split('/')[-2]); cls[(p[0], p[1], pat)] = 1   # (a file's first dump of a list; a later folder's over an earlier)
# the searches since o23, a list alone or its mesh
since = {}
def scan(fn, tag):
	seen = set()
	for l in open(fn, errors='replace'):
		m = re.match(r'\s*invert: (\S+) cluster at (\d+) \((\d+) tris, (\d+) list, (\d+) strips\):(.*)', l)
		if not m: continue
		k = (m.group(1), m.group(2), m.group(3)); s = m.group(6)
		w = re.findall(r'\[wide([^:]*): (left|solved) after (\d+) runs \(first orders (.*?)\): ?(round (\d+) of (\d+) wrong|every round right[^\]]*)?[^\]]*\]', s)
		r = []
		if 'collision triangles exchanged: solved' in s: r.append('twins: solved')
		if 'start from the order without' in s: r.append('HintStart')
		for sw, res, runs, fo, tail, f, g in w:
			fr = re.search(r'furthest first, (\d+) runs', fo); sc = re.search(r'short moves, (\d+) runs, (\d+) steps', fo)
			r.append('wide%s %s (%s%s runs%s)' % (sw, res, ('short %s runs %s steps, ' % sc.groups()) if sc else '', fr.group(1) if fr else runs, (', round %s of %s' % (f, g)) if f else (', ' + tail.strip() if tail else '')))
		if not r:
			if ' left after ' not in s and 'solved after' in s: r.append('solved by the searches before')
			elif 'with collision: left' in s and 'without: solved' in s: r.append('still the collision order only')
			else: r.append('left, no wide line')
		if k in since and r == ['solved by the searches before']: continue
		since[k] = (since[k] + ' || ' if k in since and tag.startswith('a8 s') and 'a8 w' in since[k] else '') + '; '.join(r) + ' [%s]' % tag
for fn in ['../a2/w141a.out'] + sorted(glob.glob('w/*.out')) + sorted(glob.glob('s/*.out')): scan(fn, 'a2 w141a, whole mesh' if 'w141a' in fn else 'a8 w: b141, list alone' if fn.startswith('w') else 'a8 s: b4 wide + sweep + short, list alone')
# classes and causes written in the agents' notes (a1\NOTES.md 12/21 morning; a2\NOTES.md 13-18)
N = {
 'grdggltchmp 5317': 'a1 (A) list part [98 97]; a2: the pair wants 34, 43.. first (ListPred); exchange took it 10 -> 22 of 23',
 'grdggltchmp 5764': 'a1 (A) list part', 'grdggltchmp 795': 'a1 (A) list part; exchange 8 -> 9',
 'grdggltchmp 4491': 'a1 (B) strip of 12 from 285 or from 89',
 'grdrratad01 0': 'a1 (A); exchange 5 -> 7', 'grmrratad01 0': 'a1 (A), = grdrratad01 0', 'grdrratad01 1895': 'a1 (A)', 'grmrratad01 1895': 'a1 (A), = grdrratad01 1895',
 'grmrratad00 1895': 'a1 (A)', 'gowrratad00 1895': '= grmrratad00 1895 (a1 (A))', 'grmrratad00 0': 'a1 (B) strip of 12; exchange 17 -> 18', 'gowrratad00 0': '= grmrratad00 0 (a1 (B))',
 'grmctank_00 378': 'a1 (A) [36 37]; a2 by hand: needs face 23 right behind 18 with 18 kept at 156: a far face must come in before; no local move',
 'grzzboss_00 5352': 'a1 (A) [71 70 69], the one real direction case (a2); round 11 needs strip face 121 (worth 8) first, bringing 1417 in at place 34; solved without the collision data',
 'grmmmortrd0 0': 'a1 (A) 8 list faces; exchange 7 -> 8', 'grdrrata_00 60': 'a1 (A) [119 120] wants 105',
 'grdzzobby00 0': 'a1 (A)', 'grdzzobby01 0': 'a1 (A), = grdzzobby00 0',
 'grmggrunt00 7240': 'a1 (B) strip of 10 forward / back; solved without the collision data',
 'grdislim_01 347': 'a1 (B) strip of 10; exchange 21 -> 23', 'grdislim_00 347': '= grdislim_01 347 without collision data',
 'grmppreda00 0': 'a1 (B) strip of 23; exchange 6 -> 10; holds 4 twin pairs', 'grzazomba00 6615': 'a1 (B) round 0, strip of 9; a copy face absorbed into a strip (a2 10); 2 list/strip twin pairs',
 'grdzzobby00 1783': 'a1 (B) rings of 20; JointSearch 7 -> 24 of 25: the list tail (44@78 pinned by first uses)', 'grdzzobby01 1783': '= grdzzobby00 1783',
 'grdzzobby00 638': 'a1 (B) walk parity, round 1', 'grdzzobby01 638': '= grdzzobby00 638',
 'grmppreda00 6602': 'a1: 138 list faces, compiled right, only the collision order left (HintStart: start 3/4, left)', 'grmppreda00 8194': 'as 6602',
 'gom_modx_27 15': 'a2 15: collision order only -> HintStart solved (h124 MEM)', 'gomsshuttl1 18': 'a2 15: collision order only -> HintStart solved (h124 MEM)',
 'gwdmwpnd401 0': 'a2 16: two same faces (123/124, 125/126) -> TwinRelabel solved (h125 MEM)',
 'gess_elifta 36': 'a2 16: two groups of six same faces -> twins solved', 'godmdoor 953': 'a2 16: one twin pair -> twins solved (mesh SIZE -> DIFF)',
 'gowj_cage_2 0': 'a2 16: 80 twin pairs; repeats-apart passes', 'gowr_rat 0': 'a2 16: 2 list/strip twin pairs', 'gowt_rat 0': 'a2 16: 2 list/strip twin pairs',
 'gocc_sky02 0': 'a2 18 (art): commits right, strips out in another order: the turn of a strip first face; WideSearch _TurnFirst solved',
 'gomkskiff00 0': 'a2 18 (art): 4 moves needed, face 82 2 -> 103 (far, not a reset place) and a second that only works with it; WideSearch pairs solved (572 runs)',
 'gomkskiff00 1017': 'a2 18 (art): 6 moves needed, two far ones of faces that bring nothing in; WideSearch solved (250 runs)',
 'grmrrata_00 599': 'a1 12/22 (art): the one list of the mesh; strips 25 + 18 indices for 24 + 18',
 'grmmmortr00 597': 'a1 12/20: LateStart (face 97 at reset point 79 after 98): order taken, strips right; the mesh is DIFF by sums', 'grmmmortr00 951': 'as 597', 'grmmmortr00 1305': 'as 597', 'grmmmortr00 1659': 'as 597',
 'gocc_tank04 150': 'a2 15 (B) list left; one collinear face without a collision triangle', 'grmctank_00 1669': 'a2 15 (B) list left (no collision data)',
 'gomkskiff02 0': 'a2 15 (B) list left', 'gomkskiff02 1160': 'a2 15 (B) list left', 'gowr_holog 0': 'a2 15 (B) list left; 2,548 list faces: over WideSearch\'s 600',
}

# o24 (bm27 = main f39b5be: HintStart and the twins' search in, no WideSearch): the list's last invert line there, and the mesh in r24
o24 = {}; st24 = {l.split('\t')[0]: l.rstrip('\n').split('\t')[1] for l in open('../norm_r24.tsv') if '\t' in l}
for l in open('../o24.out', errors='replace'):
	m = re.match(r'\s*invert: (\S+) cluster at (\d+) \((\d+) tris, (\d+) list, (\d+) strips\):(.*)', l)
	if not m: continue
	x = m.group(6)
	if 'exchanged: solved' in x: r = 'solved (twins)'
	elif ' left after ' not in x: r = 'solved'
	elif 'late start' in x and "order taken" in x: r = 'late start (order taken)'
	elif 'with collision: left' in x and 'without: solved' in x: r = 'collision order only'
	else:
		w = re.search(r'with collision: left after (\d+) runs[^:]*: round (\d+) of (\d+)', x); o = re.search(r'without: left after (\d+) runs[^:]*: round (\d+) of (\d+)', x)
		r = 'left' + (' (with %s of %s' % (w.group(2), w.group(3)) if w else ' (') + ((', ' if w else '') + 'without %s of %s' % (o.group(2), o.group(3)) if o else '') + ')'
	o24[(m.group(1), m.group(2), m.group(3))] = r
tw = {}
for r in B:
	if r[-1]: tw.setdefault(r[-1], []).append(r[0] + ' ' + r[2])
out = [hdr + ['cls8_class', 'cls8_detail', 'cls8_from', 'since_o23', 'notes_class', 'o24', 'r24']]
for r in B:
	k = (r[0], r[2]); c = cls.get(k)
	if c == 1: c = None
	if not c and r[-1]:
		g = r[-1].split(); c0 = cls.get((g[0], g[1]))
		if not c0:
			for o in tw.get(r[-1], []):
				c0 = c0 or cls.get(tuple(o.split()))
		if c0: c = (c0[0], '(twin list) ' + c0[1], c0[2])
	s = since.get((r[0], r[2], r[3]), '')
	if not s and r[-1]:
		for o in tw.get(r[-1], []):
			m, cl = o.split()
			if since.get((m, cl, r[3])): s = '(twin list %s) ' % o + since[(m, cl, r[3])]; break
	out.append(r + list(c or ('', '', '')) + [s, N.get(r[0] + ' ' + r[2], ''), o24.get((r[0], r[2], r[3]), 'no line'), st24.get(r[0], '?')])
open('lists_o23.tsv', 'w').write('\n'.join('\t'.join(r) for r in out) + '\n')
print(len(out) - 1, 'lists;', sum(1 for r in out[1:] if r[-7]), 'with a class;', sum(1 for r in out[1:] if r[-4]), 'with a result since o23')
C = collections.Counter(r[-7].split(';')[0].split(' (')[0] for r in out[1:] if r[-7]); print(C.most_common())
