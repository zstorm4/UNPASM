# wmasked.py <tag or master.mst> [world[=copy]...] [-v] : each compiled world (.wld entry) against retail, piece by piece and section by section, with the bytes
# pasm writes without setting them (its own heap leftovers) left out of the compare. The world scorer; the mesh one is ..\masked2.py.
#   <tag> = a master (its .wld entries are taken into ..\..\allbytes\<its name>, again when their bytes changed; with worlds named, only
#   those: use a COPY, never a live master), or a folder of raw .wld entries: ..\..\allbytes\<tag> if that exists, else the path itself.
#   world=copy: retail's <world> against the entry <copy> (a test copy's name). Retail: ..\..\allbytes\ret.
#   Needs vol_<tag>\ + sec_<tag>.tsv (the volume meshes and their sections); made here when missing (wsplit.py, `lmtools secdump`;
#   lmtools = env WMASKED_LMTOOLS or ..\bm34\lmtools.exe). Delete both to redo them after the entries change.
# Writes w_<tag>.tsv (a line a world), w_<tag>_pieces.tsv (a line a piece of each world) and w_<tag>_fields.tsv (same-size pieces:
# the differing bytes by section and offset in its record).
#
# A world = header (44) + mesh offsets + mesh sizes | volume meshes (FMesh_t each, offsets from its own start) | vis data (FVisData_t,
# offsets from its start) | streaming data | init block (FData_WorldInitHeader_t 16, then CFWorldShapeInit[], offsets from that array).
# Each piece holds only offsets from its own start, so pieces are compared one by one even when the world's size differs.
#   EXACT  every byte equal
#   MEM    equal apart from pasm's memory bytes (the mask below)
#   LIT    equal apart from those and from the colours pasm's bake computes (12/24, the user: "the world scorer should do that"):
#          red, green and blue of the vertex-radiosity vertices and of the objects' colour streams. A world is MATCHED at EXACT, MEM or LIT.
#          Every other colour is the artist's and is scored: 'artist colour' (lightmapped, unlit, additive and undrawn vertices) and
#          'computed colour alpha' / 'object colour alpha' (pasm carries the source's alpha through: LightMapGen.cpp 468, LightingSolution.cpp 471).
#          Who made a colour is retail's own fact, one table for everybody: vkind.tsv (w1\py\mkvkind.py; `lmtools vertkinds`).
#   DIFF   same size, real differences: "<section>:<bytes>" per section kind
#   SIZE   another size: for each kind, "<kind> n a/b" (count), "<kind> bytes a/b", or "<kind>:<bytes>" for content compared in order
#          (pointer fields left out; data kinds only where the count and bytes are equal)
#
# THE MASK (pasm's memory bytes), each proven from pasm's code; nothing else is masked:
#   volume meshes: the object-mesh mask of masked2.py, same code path (CKongToMLMesh::Convert, ApeToWorldFile.cpp 478):
#     name bytes after the terminator; FMeshSeg_t +21..23; FMeshMaterial_t +35 (non-angular), +37, +40..43 nDrawKey;
#     FkDOP_Node_t +13, and +12 of a node that is no leaf; a light's +31, +47; the 2 bytes after a leaf's odd count of collision
#     indices; the 4 after an odd count of collision normals.
#     Spare motifs (12/24, W5): 20 zero bytes for each material without an environment motif, or none, a whole world alike: ApeToKongFormat.cpp's
#     local KongMatProp never sets bEnviroMotifOn, so pasm's stack decides (MESH_NOTES.md). Retail has them in City 5, Journey 1, Comm 2,
#     Repair 1 and Corrosion. Taken out only where every volume mesh of the world has exactly that many and the other side none.
#   vis data: none. Every block is fang_MallocAndZero (KongToVisFile.cpp 1212-1217, fvis.cpp fvis_PackPortalData), every light
#     fang_MemZero'd (KongToVisFile.cpp 2097), pointers become offsets.
#   init block: none. fang_MallocAndZero (KongToWorldInitFile.cpp 139 / 310), colours memset 0 before they are filled (1284).
#   header, tables, padding: none (fang_MemZero 332; pads written as zero bytes).
#
# The colour columns: art_bad/art_all = artist-coloured vertices of retail whose place, normal and UVs we hold but with another colour, out of
# those we hold at all, whatever the order (so it can be read before the order is right); lit_bytes = masked colour bytes that differ.
import sys, os, struct, glob, collections, subprocess, bisect, re, array
HERE = os.path.dirname(os.path.abspath(__file__)); ALL = os.path.join(HERE, '..', '..', 'allbytes')
args = [x for x in sys.argv[1:] if not x.startswith('-')]; VERB = '-v' in sys.argv
U = struct.unpack_from
COPY = dict(x.lower().split('=') if '=' in x else (x.lower(), x.lower()) for x in args[1:]); only = set(COPY)
RET = os.path.join(ALL, 'ret')
def frommst(p):
	# the master's .wld entries (Mst.cs: 36 bytes each: name 16, flags, offset, bytes, ...), those asked for or all; other bytes than before redo the cuts...
	t = os.path.basename(p)[:-4]; d = os.path.join(ALL, t); os.makedirs(d, exist_ok=True); want = set(COPY.values()); n = 0; redo = False
	with open(p, 'rb') as f:
		h = U('<8I', f.read(0x6C), 0); e = f.read(h[3] * 36)
		for i in range(h[3]):
			nm = e[i*36:i*36+16].split(b'\0')[0].decode('ascii', 'replace').lower()
			if not nm.endswith('.wld') or (want and nm[:-4] not in want): continue
			f.seek(U('<I', e, i * 36 + 20)[0]); a = f.read(U('<I', e, i * 36 + 24)[0]); q = os.path.join(d, nm); n += 1
			if U('<I', a, 0)[0] != len(a): sys.exit('%s: not a world' % nm)
			if os.path.exists(q) and open(q, 'rb').read() == a: continue
			open(q, 'wb').write(a); redo = True
	if not n: sys.exit('%s: no such world in it' % p)
	if redo and os.path.exists(os.path.join(HERE, 'sec_%s.tsv' % t)): os.remove(os.path.join(HERE, 'sec_%s.tsv' % t))
	return t
tag = args[0]
if tag.lower().endswith('.mst'): tag = frommst(tag)
OUR = os.path.join(ALL, tag) if os.path.isdir(os.path.join(ALL, tag)) else tag
tagn = os.path.basename(os.path.normpath(tag))

def secload(t, src):
	p = os.path.join(HERE, 'sec_%s.tsv' % t); v = os.path.join(HERE, 'vol_%s' % t)
	if not os.path.exists(p):
		subprocess.check_call([sys.executable, '-I', os.path.join(HERE, 'wsplit.py'), src, v])
		subprocess.check_call([os.environ.get('WMASKED_LMTOOLS', os.path.join(HERE, '..', 'bm34', 'lmtools.exe')), 'secdump', v, p])
	d = collections.defaultdict(list)
	for l in open(p, encoding='utf-8'):
		n, k, o, b = l.rstrip('\n').split('\t')
		if k != 'file': d[n].append((k, int(o), int(b)))
	return d

MHDR = [(0,16,'mesh hdr name'),(16,16,'mesh hdr sphere'),(32,24,'mesh hdr box'),(56,2,'mesh hdr flags'),(58,2,'mesh hdr collmask'),(60,12,'mesh hdr counts'),(72,32,'mesh hdr lod dist'),(104,32,'mesh hdr pointers')]
# (kinds that hold no offsets: compared in order when a piece's size differs)
DATA = {'vertices', 'indices', 'collision indices', 'collision normals', 'lightmap UVs', 'collision packet', 'basis vectors', 'index counts',
	'collision root vertices', 'collision intervals', 'cell tree node', 'portal', 'plane', 'light', 'portal indices', 'colours', 'string',
	'game string', 'spline points', 'shape line', 'shape box', 'shape sphere', 'shape cylinder', 'mesh hdr sphere', 'mesh hdr box',
	'mesh hdr flags', 'mesh hdr collmask', 'mesh hdr counts', 'mesh hdr lod dist', 'segment', 'diffuse motif', 'environment motif',
	'emissive motif', 'specular motif'}
# (kinds with pointer fields: compared in order with those fields left out: kind -> [(offset, bytes)])
PTRS = {'volume': [(4, 12), (112, 4)], 'cell': [(20, 4)], 'vis header': [(12, 4), (60, 16)], 'shape init': [(4, 4), (60, 4)],
	'shape mesh': [(0, 20), (52, 4)], 'colour stream': [(4, 4)], 'shape spline': [(8, 4)], 'game header': [(0, 4), (8, 4)],
	'game table': [(0, 4), (12, 4)], 'game field': [(4, 4)], 'init header': []}

# (records of a fixed size: a difference is counted by its offset in the record, w_<tag>_fields.tsv)
REC = {'material': 72, 'cluster': 24, 'texture instance': 28, 'strip': 8, 'collision packet': 8, 'collision node': 16, 'collision tree': 68,
	'volume': 124, 'volume key': 12, 'portal': 92, 'cell': 24, 'plane': 32, 'shape init': 64, 'shape mesh': 56, 'cell tree node': 32,
	'vertex buffer': 48, 'segment': 24, 'FDX8Mesh_t': 44, 'FDX8MeshMaterial_t': 8, 'light': 156, 'texture layer ID': 24, 'colour stream': 8,
	'diffuse motif': 20, 'environment motif': 20, 'emissive motif': 20, 'specular motif': 20, 'collision normals': 12, 'game table': 16,
	'game field': 12, 'colours': 4, 'lightmap UVs': 8, 'basis vectors': 24, 'collision intervals': 8, 'collision root vertices': 12}
# FDX8VB_TYPE_*: bytes, then (offset, name) of each field (XbMesh.cs _aVBTypes)...
VBT = {0: (36, [(0, 'position'), (12, 'normal'), (24, 'colour'), (28, 'UV')]), 1: (44, [(0, 'position'), (12, 'normal'), (24, 'colour'), (28, 'UV')]),
	2: (48, [(0, 'position'), (12, 'weights'), (24, 'normal'), (36, 'colour'), (40, 'UV')]), 3: (56, [(0, 'position'), (12, 'weights'), (24, 'normal'), (36, 'colour'), (40, 'UV')]),
	4: (40, [(0, 'position'), (16, 'colour'), (24, 'UV')]), 5: (16, [(0, 'position'), (12, 'colour')]), 6: (24, [(0, 'position'), (12, 'colour'), (16, 'UV')]),
	7: (52, [(0, 'position'), (12, 'normal'), (24, 'colour'), (28, 'UV')])}
def vfield(ty, r):
	n = 'position'
	for o, k in VBT[ty][1]:
		if r >= o: n = k
	return n
# (who made each vertex's colour: (world, mesh, buffer) -> a character a vertex, V = pasm's vertex radiosity; retail's numbering)
VK = {}
def vkload(worlds):
	for l in open(os.path.join(HERE, 'vkind.tsv')):
		w, m, b, r = l.rstrip('\n').split('\t')
		if w in worlds: VK[(w, int(m), int(b))] = b''.join(c.encode() * int(n) for n, c in re.findall(r'(\d+)(\w)', r))
FIELDS = collections.Counter(); FWORLDS = collections.defaultdict(set)

class Piece:
	def __init__(s, name, a, base): s.name = name; s.a = a; s.base = base; s.secs = []; s.mask = None; s.lit = None; s.vb = {}; s.kinds = {}
	def index(s):
		# for each byte, the section that names it (the last added wins), -1 = none...
		x = array.array('i', [-1]) * len(s.a)
		for j, (k, o, b) in enumerate(s.secs): x[o:o+b] = array.array('i', [j]) * b
		return x
	def add(s, k, o, b):
		if b > 0 and o >= 0 and o + b <= len(s.a): s.secs.append((k, o, b)); return True
		return False

def cstr(a, o):
	e = a.index(0, o) if 0 in a[o:o+4096] else o
	return e - o + 1

def mesh_mask(a, secs):
	# masked2.py's maskof, unchanged...
	m = bytearray(len(a))
	z = a[:16].index(0) if 0 in a[:16] else 15
	if a[0:4] == b'\0\0\0\0' and a[4] != 0: z = a.index(0, 4, 16) if 0 in a[4:16] else 15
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
	return m[:len(a)]

def vis_piece(a, base):
	p = Piece('vis', a, base); p.add('vis header', 0, 76)
	nP, nC, nV, nL = U('<4H', a, 0); nNodes = U('<H', a, 10)[0]; pNodes = U('<I', a, 12)[0]
	pP, pV, pC, pL = U('<4I', a, 60)
	for i in range(nNodes): p.add('cell tree node', pNodes + 32 * i, 32)
	for i in range(nP): p.add('portal', pP + 92 * i, 92)
	for i in range(nV):
		o = pV + 124 * i
		if not p.add('volume', o, 124): break
		p.add('volume key', o + 4, 12)
		n = a[o+32]; q = U('<I', a, o + 112)[0]
		if n and q: p.add('portal indices', q, 2 * n)
	for i in range(nC):
		o = pC + 24 * i
		if not p.add('cell', o, 24): break
		n = a[o+18]; q = U('<I', a, o + 20)[0]
		for j in range(n): p.add('plane', q + 32 * j, 32)
	for i in range(nL): p.add('light', pL + 156 * i, 156)
	return p

def game_data(p, a, g, seen):
	if g in seen: return
	seen.add(g)
	if not p.add('game header', g, 16): return
	nT, pT = U('<2I', a, g + 4)
	for t in range(nT):
		o = g + pT + 16 * t
		if not p.add('game table', o, 16): return
		ks = g + U('<I', a, o)[0]
		if ks not in seen: seen.add(ks); p.add('game string', ks, cstr(a, ks))
		nF = U('<H', a, o + 8)[0]; pF = g + U('<I', a, o + 12)[0]
		for f in range(nF):
			m = pF + 12 * f
			if not p.add('game field', m, 12): return
			ty, v, ln = U('<3I', a, m)
			if ty == 1: continue
			s = g + v
			if s in seen: continue
			seen.add(s)
			if ty == 0: p.add('game string', s, cstr(a, s))
			else:
				e = s
				while e + 1 < len(a) and a[e:e+2] != b'\0\0': e += 2
				p.add('game string', s, e + 2 - s)

SHAPES = {1: ('shape line', 4), 3: ('shape box', 12), 4: ('shape sphere', 4), 5: ('shape cylinder', 8)}
def init_piece(a, base):
	p = Piece('init', a, base)
	if len(a) < 16: return p
	p.add('init header', 0, 16); n = U('<I', a, 0)[0]; B = 16; seen = set()
	def s_(o):
		if o and o not in seen: seen.add(o); p.add('string', o, cstr(a, o))
	for i in range(n):
		o = B + 64 * i
		if not p.add('shape init', o, 64): break
		ty, sh = U('<2I', a, o); gd = U('<I', a, o + 60)[0]
		if gd: game_data(p, a, B + gd, seen)
		k = B + sh
		if ty in SHAPES: p.add(SHAPES[ty][0], k, SHAPES[ty][1])
		elif ty == 2:
			p.add('shape spline', k, 12); np_, cl, pa = U('<3I', a, k); p.add('spline points', B + pa, 12 * np_)
		elif ty == 6:
			if not p.add('shape mesh', k, 56): continue
			s_(B + U('<I', a, k)[0])
			for l in range(4):
				q = U('<I', a, k + 4 + 4 * l)[0]
				if q: s_(B + q)
			ns = a[k+48]; ps = B + U('<I', a, k + 52)[0]
			for c in range(ns):
				m = ps + 8 * c
				if not p.add('colour stream', m, 8): break
				nc = U('<H', a, m + 2)[0]; pc = U('<I', a, m + 4)[0]
				if nc and pc: p.add('colours', B + pc, 4 * nc)
	return p

def split(a, w, S, w0=None):
	# the world's pieces in file order...
	h = U('<11I', a, 0); n, po, ps = h[1], h[2], h[3]; P = []
	offs = U('<%dI' % n, a, po); sizes = U('<%dI' % n, a, ps)
	first = offs[0] if n else h[5]
	t = Piece('header', a[:first], 0); t.add('world header', 0, 44); t.add('mesh offsets', po, 4 * n); t.add('mesh sizes', ps, 4 * n); P.append(t)
	for i in range(n):
		m = Piece('mesh %03d' % i, a[offs[i]:offs[i]+sizes[i]], offs[i])
		for o, b, k in MHDR: m.add(k, o, b)
		secs = S['%s_v%03d' % (w, i)]
		for k, o, b in secs: m.add(k, o, b)
		for k, o, b in secs:
			if k == 'vertex buffer' and m.a[o+24] in VBT and U('<H', m.a, o + 12)[0] == VBT[m.a[o+24]][0]: m.vb[U('<I', m.a, o + 44)[0]] = m.a[o+24]
		m.mask = mesh_mask(m.a, secs); P.append(m)
		vs = [(o, b) for k, o, b in secs if k == 'vertices']
		for j, (o, b) in enumerate(vs):
			ty = m.vb.get(o); kk = VK.get((w0, i, j)) if w0 else None
			if ty is None or kk is None: continue
			st = VBT[ty][0]
			if len(kk) != b // st: raise ValueError('%s mesh %d buffer %d: vkind.tsv has %d vertices, retail %d' % (w0, i, j, len(kk), b // st))
			m.kinds[o] = kk; co = [f[0] for f in VBT[ty][1] if f[1] == 'colour'][0]
			if m.lit is None: m.lit = bytearray(len(m.a))
			for v, c in enumerate(kk):
				if c == 86: p = o + v * st + co; m.lit[p:p+3] = b'\1\1\1'
	v = vis_piece(a[h[5]:h[5]+h[6]], h[5]); P.append(v)
	if h[8]: s = Piece('streaming', a[h[7]:h[7]+h[8]], h[7]); s.add('streaming data', 0, h[8]); P.append(s)
	ini = init_piece(a[h[9]:h[9]+h[10]], h[9]); ini.lit = bytearray(len(ini.a))
	for k, o, b in ini.secs:
		if k == 'colours': ini.lit[o:o+b] = b'\1\1\1\0' * (b // 4)
	P.append(ini)
	# The bytes between pieces. Between meshes: utils_PadFileSize, zero bytes. Before the vis data, the streaming data and the init
	# block: `u8 nZero = 0; fwrite( &nZero, 1, nPadBytes, ... )` (ApeToWorldFile.cpp 1796, 1856, 1863, 1870): one zero byte, then
	# whatever follows nZero on pasm's stack. Returned as (zero pads joined, [stack pad, ...])...
	cov = bytearray(len(a))
	for q in P: cov[q.base:q.base+len(q.a)] = b'\1' * len(q.a)
	stack = []; ends = [(offs[-1] + sizes[-1] if n else first, h[5]), (h[5] + h[6], h[7] if h[8] or h[7] else h[9]), (h[7] + h[8] if h[7] else h[5] + h[6], h[9])]
	for s, e in ends:
		if e > s: stack.append(a[s:e]); cov[s:e] = b'\1' * (e - s)
		else: stack.append(b'')
	pad = bytes(a[i] for i in range(len(a)) if not cov[i])
	return P, (pad, stack)

def volkeys(p):
	return [U('<3I', p.a, o) for k, o, b in p.secs if k == 'volume key']

_NZ = re.compile(rb'[^\x00]+'); _T255 = bytes([0] + [255] * 255)
def cmp_same(pa, pb, w=''):
	# same size: byte by byte...
	a, b = pa.a, pb.a
	if a == b: return 'EXACT', {}, 0, 0
	n = len(a); nl = 0; x = int.from_bytes(a, 'little') ^ int.from_bytes(b, 'little'); nm = 0
	if pa.mask:
		mi = int.from_bytes(bytes(pa.mask).translate(_T255), 'little')
		nm = n - (x & mi).to_bytes(n, 'little').count(0); x &= ~mi
	if pa.lit and x:
		mi = int.from_bytes(bytes(pa.lit).translate(_T255), 'little')
		nl = n - (x & mi).to_bytes(n, 'little').count(0); x &= ~mi
	d = x.to_bytes(n, 'little')
	if not x: return ('LIT' if nl else 'MEM'), {}, nm, nl
	c = collections.Counter(); idx = pa.index(); gap = pa.name.split()[0] + ' gap'; secs = pa.secs
	for r in _NZ.finditer(d):
		for i in range(r.start(), r.end()):
			if not d[i]: continue
			j = idx[i]
			if j < 0: c[gap] += 1; FIELDS[(gap, -1)] += 1; FWORLDS[(gap, -1)].add(w); continue
			k, o, bb = secs[j]
			if k == 'vertices':
				ty = pa.vb.get(o)
				if ty is not None:
					rr = (i - o) % VBT[ty][0]; k = vfield(ty, rr); kk = pa.kinds.get(o)
					k = 'vertex ' + k if k != 'colour' else 'computed colour alpha' if kk and kk[(i - o) // VBT[ty][0]] == 86 else 'artist colour'; key = (k, rr - [f for f in VBT[ty][1] if f[0] <= rr][-1][0])
				else: key = (k, -1)
			elif k == 'colours': k = 'object colour alpha'; key = (k, 3)
			elif k in REC: key = (k, (i - o) % REC[k])
			elif k.startswith('mesh hdr') or k in ('vis header', 'world header', 'init header', 'shape cylinder', 'shape box', 'shape sphere', 'shape line', 'shape spline'): key = (k, i - o)
			else: key = (k, -1)
			c[k] += 1; FIELDS[key] += 1; FWORLDS[key].add(w)
	return 'DIFF', c, nm, nl

def artcol(pa, pb):
	# retail's artist-coloured vertices that ours holds (place, normal, UVs), and how many of them only with another colour...
	have = collections.defaultdict(set)
	for k, o, b in pb.secs:
		if k == 'vertices' and pb.vb.get(o) is not None:
			st = VBT[pb.vb[o]][0]; co = [f[0] for f in VBT[pb.vb[o]][1] if f[1] == 'colour'][0]; a = pb.a
			for i in range(o, o + b, st): have[a[i:i+co] + a[i+co+4:i+st]].add(a[i+co:i+co+4])
	nb = na = 0
	for o, kk in pa.kinds.items():
		st = VBT[pa.vb[o]][0]; co = [f[0] for f in VBT[pa.vb[o]][1] if f[1] == 'colour'][0]; a = pa.a
		for v, c in enumerate(kk):
			i = o + v * st; q = have.get(a[i:i+co] + a[i+co+4:i+st])
			if not q or c == 86: continue
			na += 1; nb += a[i+co:i+co+4] not in q
	return nb, na

def vorder(pa, pb):
	# of the vertex buffers that differ, how many hold retail's vertices in another order (colours left out)...
	no = nd = 0
	for (k, o, b), (k2, o2, b2) in zip([x for x in pa.secs if x[0] == 'vertices'], [x for x in pb.secs if x[0] == 'vertices']):
		ty = pa.vb.get(o)
		if ty is None or b != b2 or pa.a[o:o+b] == pb.a[o2:o2+b2]: continue
		st = VBT[ty][0]; co = [f[0] for f in VBT[ty][1] if f[1] == 'colour'][0]
		ra = collections.Counter(pa.a[i:i+co] + pa.a[i+co+4:i+st] for i in range(o, o + b, st))
		rb = collections.Counter(pb.a[i:i+co] + pb.a[i+co+4:i+st] for i in range(o2, o2 + b, st))
		if ra == rb: no += 1
		nd += 1
	return no, nd

def bykind(p):
	d = collections.OrderedDict(); seen = set()
	for k, o, b in p.secs:
		if (k, o) in seen: continue		# (shared pieces count once)
		seen.add((k, o)); d.setdefault(k, []).append((o, b))
	return d

def cmp_size(pa, pb):
	# another size: by kind, in order...
	A = bykind(pa); B = bykind(pb); c = collections.OrderedDict()
	for k in list(A) + [k for k in B if k not in A]:
		la = A.get(k, []); lb = B.get(k, [])
		if len(la) != len(lb): c['%s n %d/%d' % (k, len(la), len(lb))] = abs(len(la) - len(lb))
		ba = sum(x[1] for x in la); bb = sum(x[1] for x in lb)
		if ba != bb: c['%s bytes %d/%d' % (k, ba, bb)] = abs(ba - bb); continue
		if len(la) != len(lb) or [x[1] for x in la] != [x[1] for x in lb]:
			if k not in DATA: continue
		if k in DATA or k in PTRS:
			sk = PTRS.get(k, []); nd = 0
			for (oa, n), (ob, n2) in zip(la, lb):
				if n != n2: break
				xa = pa.a[oa:oa+n]; xb = pb.a[ob:ob+n]
				if xa == xb: continue
				for i in range(n):
					if xa[i] != xb[i] and not any(s <= i < s + l for s, l in sk) and not (pa.mask and pa.mask[oa+i]) and not (pa.lit and pa.lit[oa+i]): nd += 1
			else:
				if nd: c[k] = nd
				continue
			# (pieces of other lengths in a row: compare the bytes joined)
			ja = b''.join(pa.a[o:o+n] for o, n in la); jb = b''.join(pb.a[o:o+n] for o, n in lb)
			nd = sum(1 for i in range(len(ja)) if ja[i] != jb[i])
			if nd: c[k + ' (joined)'] = nd
	return c

def spares(p):
	# (the 20-byte zero slots between the first motif and the first register that nothing points at; the materials without an environment motif)
	mot = {o for k, o, b in p.secs if k.endswith('motif')}; regs = [o for k, o, b in p.secs if k in ('surface registers', 'light registers')]
	nm = sum(1 for k, o, b in p.secs if k == 'material'); need = nm - len({o for k, o, b in p.secs if k == 'environment motif'})
	if not mot or not regs: return [], need
	return [o for o in range(min(mot), min(regs), 20) if o not in mot and p.a[o:o+20] == bytes(20)], need

def despare(p, q, cuts):
	# p with those slots taken out and each word that is an offset past them moved down, where that gives q's word; never in data that
	# holds no offsets, where a word 20*k off is a real difference (masked2.py's despare)...
	sh = lambda o: o - 20 * bisect.bisect_right(cuts, o - 1); nb = bytearray(); lit = bytearray(); at = 0
	for c in cuts + [len(p.a)]:
		nb += p.a[at:c]
		if p.lit: lit += p.lit[at:c]
		at = c + 20
	z = Piece(p.name, b'', p.base); z.secs = [(k, sh(o), b) for k, o, b in p.secs]; z.vb = {sh(o): t for o, t in p.vb.items()}; z.kinds = {sh(o): t for o, t in p.kinds.items()}
	if p.lit: z.lit = lit
	n = len(nb); own = [''] * n
	for k, o, b in z.secs: own[o:o+b] = [k] * len(own[o:o+b])
	b = q.a
	for i in range(0, min(n, len(b)) - 3, 4):
		if nb[i:i+4] == b[i:i+4]: continue
		v = U('<I', nb, i)[0]
		if cuts[0] < v <= len(p.a) and struct.pack('<I', sh(v)) == b[i:i+4] and not any(own[j] in DATA for j in range(i, i + 4)): nb[i:i+4] = b[i:i+4]
	for i in [o + 24 for k, o, bb in z.secs if k == 'texture instance'] + [i for i in range(0, min(n, len(b)) - 1, 2) if own[i] == '']:
		# (16-bit offsets: a texture instance's, and those in bytes no section claims)
		if nb[i:i+2] != b[i:i+2]:
			v = U('<H', nb, i)[0]
			if v > cuts[0] and struct.pack('<H', sh(v)) == b[i:i+2]: nb[i:i+2] = b[i:i+2]
	z.a = bytes(nb); z.mask = mesh_mask(z.a, z.secs); return z

def worldspares(P, Q):
	# pasm's spare motifs, all or none a world: every volume mesh of P has one for each of its materials without an environment motif, Q has none...
	L = [(i, spares(p)) for i, p in enumerate(P) if p.name.startswith('mesh ')]; M = [spares(q) for q in Q if q.name.startswith('mesh ')]
	if not L or not any(c for i, (c, n) in L) or any(len(c) != n for i, (c, n) in L) or any(c for c, n in M): return {}
	return {i: c for i, (c, n) in L if c}

def score(w, SR, SO):
	a = open(os.path.join(RET, w + '.wld'), 'rb').read(); wc = COPY.get(w, w); b = open(os.path.join(OUR, wc + '.wld'), 'rb').read()
	PA, pada = split(a, w, SR, w); PB, padb = split(b, wc, SO)
	rows = []; tot = collections.Counter(); verdict = 'EXACT' if a == b else None; nmem = 0; sized = []; nlit = 0; art = [0, 0]
	if any(pada[0]) or any(padb[0]): tot['padding between meshes not zero'] += 1
	npad = 0
	for x, y in zip(pada[1], padb[1]):
		if (x[:1] not in (b'', b'\0')) or (y[:1] not in (b'', b'\0')): tot['padding first byte not zero'] += 1
		if len(x) == len(y): npad += sum(1 for i in range(1, len(x)) if x[i] != y[i])
	nsp = 0
	if len(PA) == len(PB):
		for P, Q in ((PA, PB), (PB, PA)):
			for i, c in worldspares(P, Q).items(): P[i] = despare(P[i], Q[i], c); nsp += len(c)
	if len(PA) != len(PB):
		return 'SIZE', 'pieces %d/%d (volume meshes %d/%d)' % (len(PA), len(PB), U('<I', a, 4)[0], U('<I', b, 4)[0]), rows, 0, 0, art
	for pa, pb in zip(PA, PB):
		keynote = ''
		if pa.name == 'vis':
			# FVisVolume_t::Key (+4): m_anVisitedKey[0] = CFWorldKey's global counter when a collision walk last entered the volume
			# (fworld_coll.cpp 1479 ...). The counter runs on through pasm's whole session (fworld.h 144-200), so its base is what
			# pasm compiled before this world; the differences between volumes come from the world. Masked only where ours minus
			# retail's is one constant over every volume of the world (and keys 1 and 2 are equal). A key of 0 is a volume no walk ever
			# entered (Coliseum 1 and 3, Trace): it has no base, and must be 0 in both...
			ka = volkeys(pa); kb_ = volkeys(pb)
			if len(ka) == len(kb_) and ka and all((not x[0]) == (not y[0]) for x, y in zip(ka, kb_)) and len(set((x[0] - y[0]) & 0xffffffff for x, y in zip(ka, kb_) if x[0])) == 1 and all(x[1:] == y[1:] for x, y in zip(ka, kb_)):
				pa.mask = bytearray(len(pa.a))
				for k, o, bb in pa.secs:
					if k == 'volume key': pa.mask[o:o+4] = b'\1\1\1\1'
				keynote = ' key base %+d' % next(y[0] - x[0] for x, y in zip(ka, kb_) if x[0])
			elif len(ka) == len(kb_) and ka:
				keynote = ' volume keys: %d of %d differences from volume 0 equal' % (sum(1 for x, y in zip(ka, kb_) if x[0] - ka[0][0] == y[0] - kb_[0][0]), len(ka))
		if pa.name == 'header' and len(a) != len(b):
			# (offsets and sizes follow the pieces: only the counts are compared)
			st = 'EXACT' if (U('<I', pa.a, 4)[0], U('<I', pa.a, 32)[0]) == (U('<I', pb.a, 4)[0], U('<I', pb.a, 32)[0]) else 'DIFF'
			rows.append((pa.name, st, len(pa.a), len(pb.a), 'offsets follow the sizes' if st == 'EXACT' else 'counts differ')); continue
		if pa.kinds and pa.a != pb.a: nb, na = artcol(pa, pb); art[0] += nb; art[1] += na
		elif pa.kinds: art[1] += sum(len(k) - k.count(b'V') for k in pa.kinds.values())
		if len(pa.a) == len(pb.a):
			st, c, nm, nl = cmp_same(pa, pb, w); nmem += nm; nlit += nl
			if any(k.startswith('vertex') for k in c):
				no, nd = vorder(pa, pb); keynote += ' vertex buffers differing %d, of them retail\'s vertices in another order (colours aside) %d' % (nd, no)
			for k, v in c.items(): tot[(pa.name.split()[0] + ': ' if not k.startswith(pa.name.split()[0]) else '') + k] += v
			rows.append((pa.name, st, len(pa.a), len(pb.a), ' '.join('%s:%d' % kv for kv in sorted(c.items())) + (' mem:%d' % nm if nm else '') + (' lit:%d' % nl if nl else '') + keynote))
		else:
			c = cmp_size(pa, pb); sized.append(pa.name)
			for k, v in c.items(): tot['%s: %s' % (pa.name.split()[0], k.split(' n ')[0].split(' bytes ')[0]) + (' [n]' if ' n ' in k else ' [bytes]' if ' bytes ' in k else '')] += v
			rows.append((pa.name, 'SIZE', len(pa.a), len(pb.a), ' | '.join('%s:%d' % kv if ' ' not in kv[0] or '(joined)' in kv[0] else kv[0] for kv in c.items())))
	nmem += npad
	if verdict is None:
		if sized or (len(a) != len(b) and not nsp): verdict = 'SIZE'
		elif tot: verdict = 'DIFF'
		else: verdict = 'LIT' if nlit else 'MEM'
	det = ' '.join('%s:%d' % (k.replace(' ', '_'), v) for k, v in sorted(tot.items(), key=lambda kv: -kv[1]))
	if sized: det = 'pieces of another size: %d (%s%s) ; ' % (len(sized), ','.join(sized[:6]), ',...' if len(sized) > 6 else '') + det
	if nsp: det += ' spare_motifs:%d' % nsp
	return verdict, det, rows, nmem, nlit, art

if __name__ == '__main__':
	SR = secload('ret', RET); SO = secload(tagn, OUR)
	worlds = sorted(os.path.basename(f)[:-4] for f in glob.glob(os.path.join(RET, '*.wld')))
	if only: worlds = [w for w in worlds if w in only]
	vkload(set(worlds))
	suffix = '' if not only else '_part'
	out = open(os.path.join(HERE, 'w_%s%s.tsv' % (tagn, suffix)), 'w'); outp = open(os.path.join(HERE, 'w_%s%s_pieces.tsv' % (tagn, suffix)), 'w')
	out.write('world\tverdict\tbytes_retail\tbytes_ours\tpieces\tpieces_exact\tpieces_mem\tpieces_lit\tpieces_diff\tpieces_size\tmem_bytes\tlit_bytes\tart_bad\tart_all\tdetail\n')
	outp.write('world\tpiece\tverdict\tbytes_retail\tbytes_ours\tdetail\n')
	tab = collections.Counter(); kc = collections.Counter(); kb = collections.Counter(); pc = collections.Counter()
	for w in worlds:
		if not os.path.exists(os.path.join(OUR, COPY.get(w, w) + '.wld')): out.write('%s\tMISSING\n' % w); tab['MISSING'] += 1; continue
		v, det, rows, nmem, nlit, art = score(w, SR, SO); tab[v] += 1
		st = collections.Counter(r[1] for r in rows)
		out.write('%s\t%s\t%d\t%d\t%d\t%d\t%d\t%d\t%d\t%d\t%d\t%d\t%d\t%d\t%s\n' % (w, v, os.path.getsize(os.path.join(RET, w + '.wld')), os.path.getsize(os.path.join(OUR, COPY.get(w, w) + '.wld')),
			len(rows), st['EXACT'], st['MEM'], st['LIT'], st['DIFF'], st['SIZE'], nmem, nlit, art[0], art[1], det))
		for r in rows:
			outp.write('%s\t%s\t%s\t%d\t%d\t%s\n' % ((w,) + r)); pc[(r[0].split()[0], r[1])] += 1
		for x in det.split(' ; ')[-1].split():
			k, n = x.rsplit(':', 1); kc[k] += 1; kb[k] += int(n)
		print('%-12s %-5s pieces %3d: exact %3d mem %3d lit %3d diff %3d size %3d  artist colours off %d of %d  %s' % (w, v, len(rows), st['EXACT'], st['MEM'], st['LIT'], st['DIFF'], st['SIZE'], art[0], art[1], det[:150] if not VERB else det))
	out.close(); outp.close()
	print(); print('worlds: ' + ', '.join('%s %d' % kv for kv in tab.most_common()))
	print('pieces by kind: ' + '; '.join('%s %s' % (k, ' '.join('%s %d' % (s, pc[(k, s)]) for s in ('EXACT', 'MEM', 'LIT', 'DIFF', 'SIZE') if pc[(k, s)])) for k in ('header', 'mesh', 'vis', 'streaming', 'init')))
	print('sections differing (worlds, bytes or count):')
	for k, v in kc.most_common(): print('%5d %9d  %s' % (v, kb[k], k))
	# (same-size pieces only: where in each record the differing bytes are)
	with open(os.path.join(HERE, 'w_%s%s_fields.tsv' % (tagn, suffix)), 'w') as f:
		f.write('section\toffset_in_record\tworlds\tbytes\n')
		for (k, o), v in sorted(FIELDS.items(), key=lambda kv: (kv[0][0], kv[0][1])): f.write('%s\t%s\t%d\t%d\n' % (k, o if o >= 0 else '', len(FWORLDS[(k, o)]), v))
