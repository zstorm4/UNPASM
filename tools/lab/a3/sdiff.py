# sdiff.py <raw folder> <sec tsv> [mesh ...] : the float fields that differ from retail's (segment sphere, bone sphere, material average, header), values side by side
import sys, struct, os
sys.path.insert(0, '.'); import spare
R = spare.load('../sec_ret.tsv'); raw = sys.argv[1]; O = spare.load(sys.argv[2])
names = sys.argv[3:] or [l.strip() for l in open('meshes.txt')]
def fl(b, o, n): return struct.unpack_from('<%df' % n, b, o)
def bits(b, o, n): return struct.unpack_from('<%di' % n, b, o)
for n in names:
	a = open('../ret_raw/%s.ape' % n, 'rb').read(); b = open('%s/%s.ape' % (raw, n), 'rb').read()
	sa = [(k, o, bb) for k, o, bb in R[n]]; sb = [(k, o, bb) for k, o, bb in O[n]]
	for kind, lo, hi, lab in (('segment', 0, 16, 'seg sphere'), ('bone', 288, 304, 'bone sphere'), ('material', 56, 68, 'mtl avg'), ('file', 0, 136, 'hdr')):
		la = [x for x in sa if x[0] == kind]; lb = [x for x in sb if x[0] == kind]
		for i, (x, y) in enumerate(zip(la, lb)):
			if kind == 'file':
				for o in range(0, 136, 4):
					if a[o:o+4] != b[o:o+4]: print('%s hdr +%d: ret %r ours %r (%d steps)' % (n, o, fl(a, o, 1)[0], fl(b, o, 1)[0], bits(a, o, 1)[0] - bits(b, o, 1)[0]))
				continue
			fa = a[x[1]+lo:x[1]+hi]; fb = b[y[1]+lo:y[1]+hi]
			if fa != fb:
				cnt = (hi - lo) // 4
				va = fl(fa, 0, cnt); vb = fl(fb, 0, cnt); d = [p - q for p, q in zip(bits(fa, 0, cnt), bits(fb, 0, cnt))]
				print('%s %s %d: ret %s ours %s steps %s' % (n, lab, i, ' '.join('%.9g' % v for v in va), ' '.join('%.9g' % v for v in vb), d))
