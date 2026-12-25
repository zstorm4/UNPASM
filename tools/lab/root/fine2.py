# fine2.py (as fine.py, with masked2.py's spare motifs taken out) <tag> [<tag2>] : the real differences (pasm's memory bytes left out) in finer kinds, per mesh.  fine_<tag>.tsv
import sys, os, collections, struct
sys.path.insert(0, '.'); import spare
src = open('masked2.py').read().split("out = open")[0].replace("tags = sys.argv[1:]; ", "")
exec(src)
tags = sys.argv[1:]
VBT = {0:(36,None,12,24,28),1:(44,None,12,24,28),2:(48,12,24,36,40),3:(56,12,24,36,40),5:(16,None,None,12,None),6:(24,None,None,12,16),7:(52,None,12,24,28)}
def vcomp(info, off):
	st, w, nrm, col, tc = VBT[info]
	if off < 12: return 'pos'
	if w is not None and off < nrm: return 'weight'
	if nrm is not None and off < nrm + 12: return 'normal'
	if off < col + 4: return 'color'
	return 'uv'
out = open('fine_%s.tsv' % tags[0], 'w'); tab = collections.Counter(); kc = collections.Counter()
for n in sorted(R):
	a = open('ret_raw/%s.ape' % n, 'rb').read(); b = None
	for t in tags:
		p = 'raw_%s/%s.ape' % (t, n)
		if os.path.exists(p) and os.path.getsize(p) == len(a): b = open(p, 'rb').read(); break
	if b is None: b, used = despare(n, a, tags)
	if b is None or a == b: continue
	m = maskof(a, R[n]); c = collections.Counter()
	secs = sorted((o, bb, k) for k, o, bb in R[n] if k != 'file')
	# vertex buffers: (offset, count, stride, info)
	vbs = []
	for o, bb, k in secs:
		if k == 'vertex buffer':
			cnt, st = struct.unpack_from('<IH', a, o + 8); info = struct.unpack_from('<b', a, o + 24)[0]; vo = struct.unpack_from('<I', a, o + 44)[0]
			vbs.append((vo, cnt, st, info))
	km = kindmap(R[n], len(a))
	for i in range(len(a)):
		if a[i] != b[i] and not m[i]:
			k = km[i]
			if k == 'vertices':
				for vo, cnt, st, info in vbs:
					if vo <= i < vo + cnt * st: k = 'vtx ' + vcomp(info, (i - vo) % st); break
			elif k == 'gap':
				s = i
				while km[s - 1] == 'gap': s -= 1
				k = 'gap after ' + km[s - 1]
			elif k == 'segment': k = 'segment sphere' if (i - [o for o, bb, kk in secs if kk == 'segment' and o <= i < o + bb][0]) < 16 else 'segment bones'
			elif k == 'material':
				r = i - [o for o, bb, kk in secs if kk == 'material' and o <= i < o + bb][0]
				k = 'mtl avgpos' if 56 <= r < 68 else ('mtl radius' if r == 36 else ('mtl hash' if r >= 68 else ('mtl pointers' if r < 8 or 16 <= r < 20 else 'mtl other +%d' % r)))
			elif k == 'bone':
				r = (i - [o for o, bb, kk in secs if kk == 'bone' and o <= i < o + bb][0])
				k = 'bone name' if r < 32 else ('bone matrices' if r < 288 else ('bone sphere' if r < 304 else 'bone links'))
			c[k] += 1
	# are the vertex buffers the same vertices in another order?
	if any(k.startswith('vtx') for k in c):
		same = True
		for vo, cnt, st, info in vbs:
			ra = sorted(a[vo + j * st: vo + (j + 1) * st] for j in range(cnt)); rb = sorted(b[vo + j * st: vo + (j + 1) * st] for j in range(cnt))
			if ra != rb: same = False
		if same:
			for k in [k for k in c if k.startswith('vtx')]: del c[k]
			c['vtx order only'] = 1
	if not c: continue
	out.write('%s\t%s\n' % (n, ' '.join('%s:%d' % kv for kv in sorted(c.items()))))
	for k in c: kc[k] += 1
	tab['+'.join(sorted(c))] += 1
out.close()
for k, v in kc.most_common(): print('%5d  %s' % (v, k))
print()
for k, v in tab.most_common(45): print('%5d  %s' % (v, k))
