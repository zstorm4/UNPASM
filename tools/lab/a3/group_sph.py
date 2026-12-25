# group_sph.py <fine tsv> <APE folder> <exe>: meshes whose only kinds left are bone / segment sphere, grouped by cause (sphemu's diag)
import sys, subprocess, re, os
fine, ape, exe = sys.argv[1:4]
L = []
for l in open(fine):
	n, k = l.rstrip('\n').split('\t')[:2]
	kinds = re.findall(r'([a-z][a-z ]*?):\d+', k)
	if kinds and all(x in ('bone sphere', 'segment sphere') for x in kinds): L.append(n)
env = dict(os.environ, UNPASM_SPHDIAG='1')
out = subprocess.run([exe, 'sphemu', ape, '../ret_raw'] + L, capture_output=True, text=True, env=env).stdout
segs = {}
for l in out.splitlines():
	m = re.match(r'\s+(\S+) seg (\d+) \((\d+) corners, (box|average)\): centre steps (-?\d+) (-?\d+) (-?\d+) radius steps (-?\d+)', l)
	if m: segs.setdefault(m.group(1), []).append((int(m.group(2)), int(m.group(3)), m.group(4), [int(m.group(i)) for i in (5, 6, 7)], int(m.group(8))))
def cause(n, s):
	seg, nc, kind, st, r = s
	if st == [0, 0, 0]: return 'radius only'
	if kind == 'box': return 'box, a side pinned (centre %s)' % st
	big = max(abs(x) for x in st)
	if nc >= 1000 and r == 0: return 'average, big segment (%d corners): order of the running sum' % nc
	if big > 1000: return 'average, an axis about zero (%s)' % st
	if r != 0: return 'average, centre and radius off (skinned / not emulated?)'
	return 'average, under 1000 corners'
G = {}
for n in L:
	if n not in segs: G.setdefault('no segment off by sphemu (bone only / not emulated)', []).append(n); continue
	for s in segs[n]: G.setdefault(cause(n, s).split(' (')[0] if 'big' not in cause(n, s) else 'average, big segment (1000+ corners)', []).append('%s s%d %s %s r%d' % (n, s[0], s[1], s[3], s[4]))
print('%d meshes with only sphere kinds' % len(L))
for g in sorted(G, key=lambda g: -len(G[g])):
	print('%s: %d' % (g, len(G[g])))
	for x in G[g]: print('   ', x)
