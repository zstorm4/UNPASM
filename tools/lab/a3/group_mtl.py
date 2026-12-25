# group_mtl.py <fine tsv> <APE folder> <raw compiled folder> <exe>: meshes with mtl avgpos left: each wrong compiled material, its lists, steps off retail
import sys, subprocess, re, struct
fine, ape, raw, exe = sys.argv[1:5]
def comp(folder, n):
	out = subprocess.run([exe, 'mtlemu', '%s/%s.ape' % (ape, n), '%s/%s.ape' % (folder, n)], capture_output=True, text=True).stdout
	R = []
	for l in out.splitlines():
		m = re.match(r'compiled mtl (\d+): (\d+) clusters, stored \S+ \S+ \S+\s+\((\w+) (\w+) (\w+)\)', l)
		if m: R.append((int(m.group(2)), [int(m.group(i), 16) for i in (3, 4, 5)]))
	return R
def steps(a, b):
	def k(u): return -(u & 0x7fffffff) if u & 0x80000000 else u
	return k(a) - k(b)
def fl(u): return struct.unpack('<f', struct.pack('<I', u))[0]
for l in open(fine):
	n, k = l.rstrip('\n').split('\t')[:2]
	if 'mtl avgpos' not in k: continue
	A = comp(raw, n); B = comp('../ret_raw', n)
	print('%s\t%s\t%d materials' % (n, k, len(B)))
	if len(A) != len(B): print('   material counts differ %d / %d' % (len(A), len(B))); continue
	for i, (a, b) in enumerate(zip(A, B)):
		if a[1] == b[1]: continue
		st = [steps(x, y) for x, y in zip(a[1], b[1])]
		print('   mtl %d: %d lists (retail %d), steps %s, retail %.6g %.6g %.6g' % (i, a[0], b[0], st, fl(b[1][0]), fl(b[1][1]), fl(b[1][2])))
