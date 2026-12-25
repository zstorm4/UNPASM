# vtxorder.py <mesh>... : for meshes whose VBs hold the same vertices in another order, where the order first parts and
# which display lists (clusterdump ranges) the moved vertices belong to
import sys, struct, subprocess, re
exec(open('masked2.py').read().split("out = open")[0].replace("tags = sys.argv[1:]; ", ""))
for n in sys.argv[1:]:
	a = open('ret_raw/%s.ape' % n, 'rb').read(); b = open('raw_r20/%s.ape' % n, 'rb').read()
	secs = sorted((o, bb, k) for k, o, bb in R[n] if k != 'file'); vbs = []
	for o, bb, k in secs:
		if k == 'vertex buffer':
			cnt, st = struct.unpack_from('<IH', a, o + 8); vo = struct.unpack_from('<I', a, o + 44)[0]; vbs.append((vo, cnt, st))
	cd = subprocess.run(['a4/c24/lmtools.exe'.replace('/', chr(92)), 'clusterdump', 'ret_raw/%s.ape' % n, '-v'], capture_output=True, text=True).stdout
	cl = [(int(m.group(1)), int(m.group(2)), int(m.group(3)), int(m.group(4)), m.group(0)) for m in re.finditer(r'mtl (\d+) .*?VB (\d+) list at \d+: .*?vertices (\d+)\.\.(\d+)', cd)]
	for v, (vo, cnt, st) in enumerate(vbs):
		ob = sorted(int(l.split('\t')[2]) for l in open('a4/vo/o_sec.tsv') if l.startswith(n + '\t') and l.split('\t')[1] == 'vertex buffer')[v]
		vb2 = struct.unpack_from('<I', b, ob + 44)[0]
		ra = [a[vo + j * st: vo + (j + 1) * st] for j in range(cnt)]; rb = [b[vb2 + j * st: vb2 + (j + 1) * st] for j in range(cnt)]
		if ra == rb: continue
		diff = [j for j in range(cnt) if ra[j] != rb[j]]
		lo, hi = diff[0], diff[-1]
		own = [(m, l, h) for m, vb, l, h, s in cl if vb == v and l <= hi and h >= lo]
		print('%s VB %d: %d of %d differ, %d..%d' % (n, v, len(diff), cnt, lo, hi))
		seen = set()
		for m, vb, l, h, s in cl:
			if vb != v or (l, h) in seen: continue
			seen.add((l, h))
			A = ra[l:h + 1]; B = rb[l:h + 1]
			if A == B: continue
			kind = 'own order' if sorted(A) == sorted(B) else 'set differs'
			# where the own order first parts, and does it part only after the cluster's start
			f = next(j for j in range(len(A)) if A[j] != B[j])
			print('   mtl%d [%d..%d] %s, first at +%d (%d)' % (m, l, h, kind, f, l + f))
