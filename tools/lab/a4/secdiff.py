# secdiff.py <mesh> <tag>... : which segments / materials / bones (by index) differ from retail, per raw folder (masked bytes left out)
import sys, struct
sys.path.insert(0, '.'); import spare
exec(open('masked2.py').read().split("out = open")[0].replace("tags = sys.argv[1:]; ", ""))
n = sys.argv[1]; a = open('../ret_raw/%s.ape' % n, 'rb').read(); m = maskof(a, R[n])
for d in sys.argv[2:]:
	b = open('raw_%s/%s.ape' % (d, n), 'rb').read()
	if len(b) != len(a): b, used = despare(n, a, [d])
	if b is None: print(d, 'SIZE'); continue
	out = []
	idx = {}
	for k, o, bb in sorted(R[n], key=lambda x: x[1]):
		if k not in ('segment', 'material', 'bone'): continue
		i = idx.get(k, 0); idx[k] = i + 1
		if k == 'segment': rng = (o, o + 16)
		elif k == 'material': rng = (o + 56, o + 68)
		else: rng = (o + 288, o + 304)
		bad = [j for j in range(*rng) if a[j] != b[j] and not m[j]]
		if bad:
			fa = struct.unpack_from('<4f', a, rng[0]) if k != 'material' else struct.unpack_from('<3f', a, rng[0])
			fb = struct.unpack_from('<4f', b, rng[0]) if k != 'material' else struct.unpack_from('<3f', b, rng[0])
			out.append('%s %d: %s / %s' % (k, i, ' '.join('%.9g' % x for x in fa), ' '.join('%.9g' % x for x in fb)))
	print(d); [print('  ' + l) for l in out]
