# clus.py <mesh> [dir] : the mesh's clusters (sec_ret.tsv offsets): strips, seg, VB, IB, LOD, list tris, start, min, range
import sys, struct
sys.path.insert(0, '.'); import spare
n = sys.argv[1]; d = sys.argv[2] if len(sys.argv) > 2 else 'ret_raw'
R = spare.load('sec_ret.tsv' if d == 'ret_raw' else 'sec_%s.tsv' % d[4:])
a = open('%s/%s.ape' % (d, n), 'rb').read()
for k, o, b in R[n]:
	if k == 'cluster':
		sc, fl, seg, vb, ib, part, lod = struct.unpack_from('<HBBBBBB', a, o); lt, ls, lmin, lr = struct.unpack_from('<4H', a, o + 12)
		print('cluster @%x strips %d seg %d vb %d ib %d lod %d list %d tris from %d, verts %d..%d' % (o, sc, seg, vb, ib, lod, lt, ls, lmin, lmin + lr))
