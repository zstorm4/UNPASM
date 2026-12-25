# classify.py <tag> : each mesh of raw_<tag> against ret_raw: which pieces differ.  Writes cls_<tag>.tsv, prints the table.
import sys, os, collections
T = sys.argv[1]
def load(p):
	d = collections.defaultdict(list)
	for l in open(p, encoding='utf-8'):
		n, k, o, b = l.rstrip('\n').split('\t')
		d[n].append((k, int(o), int(b)))
	return d
R = load('sec_ret.tsv'); O = load('sec_%s.tsv' % T)
HDR = [(0,16,'hdr name'),(16,16,'hdr sphere'),(32,24,'hdr box'),(56,2,'hdr flags'),(58,2,'hdr collmask'),(60,12,'hdr counts'),(72,32,'hdr lod dist'),(104,32,'hdr pointers')]
def bmap(secs, n):
	m = ['gap'] * n
	for o, b, k in HDR:
		for i in range(o, min(o + b, n)): m[i] = k
	for k, o, b in secs:
		if k == 'file': continue
		for i in range(o, min(o + b, n)): m[i] = k
	return m
def kinds(secs):
	d = {}
	seen = set()
	for k, o, b in secs:
		if k == 'file' or (k, o) in seen: continue
		seen.add((k, o)); c = d.setdefault(k, [0, 0]); c[0] += 1; c[1] += b
	return d
out = open('cls_%s.tsv' % T, 'w'); tab = collections.Counter(); first = collections.Counter(); persize = collections.Counter(); kindcount = collections.Counter()
for n in sorted(R):
	a = open('ret_raw/%s.ape' % n, 'rb').read()
	p = 'raw_%s/%s.ape' % (T, n)
	if not os.path.exists(p): out.write('%s\tMISSING\n' % n); tab['MISSING'] += 1; continue
	b = open(p, 'rb').read()
	if a == b: out.write('%s\tSAME\n' % n); tab['SAME'] += 1; continue
	if len(a) == len(b):
		ma = bmap(R[n], len(a))
		c = collections.Counter(); f = None
		for i in range(len(a)):
			if a[i] != b[i]:
				c[ma[i]] += 1
				if f is None: f = (i, ma[i])
		ks = '+'.join(sorted(c))
		out.write('%s\tsamesize\t%s\tfirst=0x%x %s\t%s\n' % (n, ks, f[0], f[1], ' '.join('%s:%d' % kv for kv in sorted(c.items()))))
		tab['samesize: ' + ks] += 1; first['samesize first: ' + f[1]] += 1
		for k in c: kindcount['samesize ' + k] += 1
	else:
		ka, kb = kinds(R[n]), kinds(O[n])
		df = []
		for k in sorted(set(ka) | set(kb)):
			x, y = ka.get(k, [0, 0]), kb.get(k, [0, 0])
			if x != y: df.append('%s:%+d/%+d' % (k, y[0] - x[0], y[1] - x[1]))
		ks = '+'.join(d.split(':')[0] for d in df)
		out.write('%s\tsize %+d\t%s\t%s\n' % (n, len(b) - len(a), ks, ' '.join(df)))
		tab['othersize: ' + ks] += 1
		for d in df: kindcount['othersize ' + d.split(':')[0]] += 1
out.close()
for t in (tab, first, kindcount):
	for k, v in t.most_common(60): print('%5d  %s' % (v, k))
	print()
