# within.py <tag> [kind...] : for same-size meshes, where inside each piece the differing bytes fall (offset in piece % stride)
import sys, os, collections
T = sys.argv[1]; want = sys.argv[2:]
STR = {'segment':24,'material':72,'collision node':16,'bone':320,'cluster':24,'strip':8,'collision packet':8,'collision tree':68,'light':156,'vertex buffer':48,'FDX8Mesh_t':44,'texture instance':28,'collision normals':12,'hdr name':16}
def load(p):
	d = collections.defaultdict(list)
	for l in open(p, encoding='utf-8'):
		n, k, o, b = l.rstrip('\n').split('\t'); d[n].append((k, int(o), int(b)))
	return d
R = load('sec_ret.tsv')
H = collections.defaultdict(collections.Counter); EX = {}; M = collections.defaultdict(set)
for n in sorted(R):
	a = open('ret_raw/%s.ape' % n, 'rb').read(); b = open('raw_%s/%s.ape' % (T, n), 'rb').read()
	if a == b or len(a) != len(b): continue
	secs = [('hdr name', 0, 16)] + R[n]
	for k, o, s in secs:
		if k == 'file' or (want and k not in want): continue
		if a[o:o+s] == b[o:o+s]: continue
		st = STR.get(k, 0)
		for i in range(s):
			if a[o+i] != b[o+i]:
				key = i % st if st else -1
				H[k][key] += 1; M[(k, key)].add(n)
				EX.setdefault((k, key), '%s @0x%x ret %s ours %s' % (n, o + i, a[o+i-(i%4 if st else 0):o+i-(i%4 if st else 0)+4].hex(), b[o+i-(i%4 if st else 0):o+i-(i%4 if st else 0)+4].hex()))
for k in H:
	print(k)
	for key, v in sorted(H[k].items()): print('   +%-4d %7d bytes in %4d meshes   %s' % (key, v, len(M[(k, key)]), EX[(k, key)]))
