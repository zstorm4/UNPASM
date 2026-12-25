# colldump.py <mesh> <dirA> <dirB> : each collision leaf's triangles (VB indices) in both, where they differ
import sys, struct
def leaves(a):
	nt = a[69]; to = struct.unpack_from('<I', a, 124)[0]; out = []
	for t in range(nt):
		o = to + t * 68; nn = struct.unpack_from('<H', a, o + 6)[0]; no = struct.unpack_from('<I', a, o + 8)[0]
		for k in range(nn):
			m = no + k * 16; pk, td = struct.unpack_from('<II', a, m); npk = a[m + 12]; ntri = struct.unpack_from('<H', a, m + 14)[0]
			if not pk: continue
			tris = [struct.unpack_from('<3H', a, td + i * 6) for i in range(ntri)]
			nrm = td + ((ntri * 6 + 3) & ~3)
			ns = [struct.unpack_from('<3f', a, nrm + i * 12) for i in range(ntri)]
			pks = [struct.unpack_from('<HHHBB', a, pk + i * 8) for i in range(npk)]
			out.append((t, k, pks, tris, ns))
	return out
n = sys.argv[1]
A = leaves(open('%s/%s.ape' % (sys.argv[2], n), 'rb').read()); B = leaves(open('%s/%s.ape' % (sys.argv[3], n), 'rb').read())
for x, y in zip(A, B):
	if x[3] != y[3] or x[4] != y[4]:
		print('tree', x[0], 'node', x[1], 'packets', x[2], y[2])
		for i in range(max(len(x[3]), len(y[3]))):
			ta = x[3][i] if i < len(x[3]) else None; tb = y[3][i] if i < len(y[3]) else None
			print('   ', ta, tb, '' if ta == tb else ('rot' if ta and tb and sorted(ta) == sorted(tb) else 'x'), '' if x[4][i] == y[4][i] else 'n %s %s' % (x[4][i], y[4][i]))
