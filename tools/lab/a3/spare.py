import sys, collections
def load(p):
	d = collections.defaultdict(list)
	for l in open(p, encoding='utf-8'):
		n, k, o, b = l.rstrip('\n').split('\t'); d[n].append((k, int(o), int(b)))
	return d
def spare(secs):
	mot = set(o for k, o, b in secs if k.endswith('motif')); regs = [o for k, o, b in secs if k in ('surface registers', 'light registers')]
	nm = sum(1 for k, o, b in secs if k == 'material'); nenv = len(set(o for k, o, b in secs if k == 'environment motif'))
	if not mot or not regs: return (0, nm, nenv)
	return ((min(regs) - min(mot)) // 20 - len(mot), nm, nenv)
if __name__ == '__main__':
	R = load('../sec_ret.tsv'); O = load('sec_%s.tsv' % sys.argv[1])
	c = collections.Counter()
	for n in sorted(R):
		r = spare(R[n]); o = spare(O[n])
		kr = 'none' if r[0] == 0 else ('all' if r[0] == r[1] - r[2] else 'some')
		ko = 'none' if o[0] == 0 else ('all' if o[0] == o[1] - o[2] else 'some')
		if r[1] - r[2] == 0: kr = ko = 'n/a (every material env)'
		c[(kr, ko)] += 1
		if kr == 'some' or ko == 'some': print(n, r, o)
	for k, v in sorted(c.items()): print(v, 'retail', k[0], '/ ours', k[1])
