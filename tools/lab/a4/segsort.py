# segsort.py <ape dir> <norm tsv>: pasm's AddMatToSeg sort (KongDef.cpp 636-718) applied to each segment's materials as the APE lists them;
# segments whose order it changes...
import sys, os, subprocess, re
T = {2,5,8,16,18,20,21,22,23,29,30,31}
st = {l.split('\t')[0]: l.rstrip('\n').split('\t')[1] for l in open(sys.argv[2])}
hits = 0
for f in sorted(os.listdir(sys.argv[1])):
	if not f.endswith('.ape'): continue
	out = subprocess.run(['./c41/lmtools.exe', 'apeinfo', os.path.join(sys.argv[1], f)], capture_output=True, text=True).stdout
	segs = []
	for l in out.split('\n'):
		if l.startswith("  seg '"): segs.append([])
		m = re.match(r'\s+mtl: shader (\d+), LOD (\d+), .*? order (-?\d+)', l)
		if m and segs: segs[-1].append((int(m.group(1)) in T, int(m.group(3)), int(m.group(2))))
	bad = []
	for s, M in enumerate(segs):
		L = []
		for i, (t, o, lod) in enumerate(M):
			at = len(L)
			for j, k in enumerate(L):
				tt, oo = M[k][0], M[k][1]
				if (t and tt and o > oo) or (not t and (tt or o > oo)): at = j; break
			L.insert(at, i)
		if L != list(range(len(M))): bad.append((s, [(i, 'T' if M[i][0] else 'O', M[i][1]) for i in L]))
	if bad:
		hits += 1
		n = f[:-4]
		print(n, st.get(n, '?'), bad[:3])
print(hits, 'meshes')
