# masked.py <tag> [<tag2>...] : each mesh against retail with the bytes pasm never sets (its own heap leftovers) left out of the compare.
# With several tags, the first whose file has retail's size is used (spare motifs come from pasm's stack: normal run / debugged run).
# Writes msk_<tag>.tsv: name, EXACT | MEM (equal but for pasm's memory bytes) | DIFF kinds | SIZE
import sys, os, collections, struct
sys.path.insert(0, '.'); import spare
tags = sys.argv[1:]; R = spare.load('sec_ret.tsv')
HDR = [(16,16,'hdr sphere'),(32,24,'hdr box'),(56,2,'hdr flags'),(58,2,'hdr collmask'),(60,12,'hdr counts'),(72,32,'hdr lod dist'),(104,32,'hdr pointers')]
def maskof(a, secs):
	m = bytearray(len(a))		# 1 = pasm's memory
	z = a[:16].index(0) if 0 in a[:16] else 15
	if a[0:4] == b'\0\0\0\0' and a[4] != 0: z = a.index(0, 4, 16) if 0 in a[4:16] else 15		# (a name whose first 4 bytes pasm zeroed: its own terminator)
	for i in range(z + 1, 16): m[i] = 1
	for k, o, b in secs:
		if k == 'segment': m[o+21:o+24] = b'\1\1\1'
		elif k == 'material':
			if a[o+32:o+35] == b'\0\0\0': m[o+35] = 1
			m[o+37] = 1; m[o+40:o+44] = b'\1\1\1\1'
		elif k == 'collision node':
			m[o+13] = 1
			if a[o:o+4] == b'\0\0\0\0': m[o+12] = 1
		elif k == 'light': m[o+31] = 1; m[o+47] = 1
		elif k == 'collision indices':
			e = o + b
			if e % 4: m[e:e+2] = b'\1\1'
		elif k == 'collision normals':
			e = o + b
			if (b // 12) % 2: m[e:e+4] = b'\1\1\1\1'
	return m
def kindmap(secs, n):
	m = ['gap'] * n
	for i in range(0, 16): m[i] = 'hdr name'
	for o, b, k in HDR:
		for i in range(o, o + b): m[i] = k
	for k, o, b in secs:
		if k != 'file':
			for i in range(o, min(o + b, n)): m[i] = k
	return m
import struct as _st
_O = {}
DATA = {'vertices', 'indices', 'collision indices', 'collision normals', 'lightmap UVs', 'collision packet', 'basis vectors', 'index counts', 'collision root vertices', 'collision intervals'}
RW = collections.Counter()		# (despare's rewrites by section kind)
def despare(n, a, tags):
	# ours with its spare motifs (20 zero bytes nothing points at, between the first motif and the first register) taken out and
	# every 4-byte word that is then an offset past them moved down, where that gives retail's word; None if the size still differs
	for t in tags:
		p = 'raw_%s/%s.ape' % (t, n)
		if not os.path.exists(p): continue
		if t not in _O: _O[t] = spare.load('sec_%s.tsv' % t)
		secs = _O[t][n]; b = open(p, 'rb').read()
		mot = set(o for k, o, bb in secs if k.endswith('motif')); regs = [o for k, o, bb in secs if k in ('surface registers', 'light registers')]
		if not mot or not regs: continue
		cuts = [o for o in range(min(mot), min(regs), 20) if o not in mot and b[o:o+20] == bytes(20)]
		if not cuts or len(b) - 20 * len(cuts) != len(a): continue
		nb = bytearray()
		prev = 0
		for c in cuts: nb += b[prev:c]; prev = c + 20
		nb += b[prev:]
		import bisect
		km = kindmap(R[n], len(a))
		for i in range(0, len(nb) - 3, 4):
			w = _st.unpack_from('<I', nb, i)[0]
			if w > cuts[0] and w <= len(b) and nb[i:i+4] != a[i:i+4]:
				w2 = w - 20 * bisect.bisect_right(cuts, w - 1)
				if _st.pack('<I', w2) == a[i:i+4]:
					# (never in data that holds no offsets: there a word 20*k off retail's is a real difference)
					if any(km[j] in DATA for j in range(i, i + 4)): RW['refused ' + km[i]] += 1; continue
					nb[i:i+4] = a[i:i+4]; RW[km[i]] += 1
		for k, o, bb in R[n]:
			if k == 'texture instance':
				w = _st.unpack_from('<H', nb, o + 24)[0]
				if w > cuts[0] and nb[o+24:o+26] != a[o+24:o+26]:
					w2 = w - 20 * bisect.bisect_right(cuts, w - 1)
					if _st.pack('<H', w2) == a[o+24:o+26]: nb[o+24:o+26] = a[o+24:o+26]; RW['texture instance 16-bit'] += 1
		for i in range(0, len(nb) - 1, 2):
			# 16-bit offsets in bytes no section claims (texture layer names)...
			if km[i] == 'gap' and nb[i:i+2] != a[i:i+2]:
				w = _st.unpack_from('<H', nb, i)[0]
				if w > cuts[0]:
					w2 = w - 20 * bisect.bisect_right(cuts, w - 1)
					if _st.pack('<H', w2) == a[i:i+2]: nb[i:i+2] = a[i:i+2]; RW['gap 16-bit'] += 1
		return bytes(nb), t + '-spares'
	return None, None
out = open('msk_%s.tsv' % tags[0], 'w'); tab = collections.Counter(); kc = collections.Counter()
for n in sorted(R):
	a = open('ret_raw/%s.ape' % n, 'rb').read(); b = None
	for t in tags:
		p = 'raw_%s/%s.ape' % (t, n)
		if os.path.exists(p) and os.path.getsize(p) == len(a): b = open(p, 'rb').read(); used = t; break
	if b is None: b, used = despare(n, a, tags)
	if b is None: out.write('%s\tSIZE\n' % n); tab['SIZE'] += 1; continue
	if a == b: out.write('%s\tEXACT\t%s\n' % (n, used)); tab['EXACT'] += 1; continue
	m = maskof(a, R[n]); km = None; c = collections.Counter(); nm = 0
	for i in range(len(a)):
		if a[i] != b[i]:
			if m[i]: nm += 1; continue
			if km is None: km = kindmap(R[n], len(a))
			c[km[i]] += 1
	if not c: out.write('%s\tMEM\t%s\t%d\n' % (n, used, nm)); tab['MEM'] += 1; continue
	out.write('%s\tDIFF\t%s\t%s\n' % (n, used, ' '.join('%s:%d' % kv for kv in sorted(c.items())))); tab['DIFF'] += 1
	for k in c: kc[k] += 1
out.close()
for k, v in tab.most_common(): print('%5d  %s' % (v, k))
print('kinds differing among DIFF:')
for k, v in kc.most_common(): print('%5d  %s' % (v, k))
print('despare rewrites by kind: ' + ', '.join('%s %d' % kv for kv in sorted(RW.items())))
