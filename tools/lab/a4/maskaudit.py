# maskaudit.py <tag> : over the meshes <tag> has EXACT / MEM, the masked bytes: how many differ, ours nonzero, retail 0 and ours not, by mask kind
import sys, collections, os
sys.path.insert(0, '.'); import spare
exec(open('masked2.py').read().split("out = open")[0].replace("tags = sys.argv[1:]; ", ""))
t = sys.argv[1]
st = {l.split('\t')[0]: l.split('\t')[1] for l in open('../norm_%s.tsv' % t) if '\t' in l}
C = collections.Counter(); M = collections.Counter()
for n, s in sorted(st.items()):
	if s not in ('EXACT', 'MEM') or n not in R: continue
	a = open('../ret_raw/%s.ape' % n, 'rb').read(); p = '../raw_%s/%s.ape' % (t, n)
	b = open(p, 'rb').read()
	if len(b) != len(a):
		b, used = despare(n, a, [t])
		if b is None: C['size?'] += 1; continue
	m = maskof(a, R[n]); km = kindmap(R[n], len(a))
	md = 0
	for i in range(len(a)):
		if not m[i]: continue
		k = km[i]; C['masked ' + k] += 1
		if a[i] != b[i]: C['differ ' + k] += 1; md = 1
		if b[i] != 0: C['ours nonzero ' + k] += 1
		if a[i] == 0 and b[i] != 0: C['retail 0, ours not ' + k] += 1
		if a[i] != 0 and b[i] == 0: C['retail not 0, ours 0 ' + k] += 1
	M['meshes with a masked byte differing' if md else 'meshes masked-identical'] += 1
for k, v in sorted(C.items()): print('%8d  %s' % (v, k))
for k, v in M.items(): print('%8d  %s' % (v, k))
