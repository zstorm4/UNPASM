# summ.py: counts over lists_o23.tsv for NOTES.md
import csv, collections, re
R = list(csv.DictReader(open('lists_o23.tsv'), delimiter='\t'))
def st(r):
	s = r['since_o23']
	if r['really_left'].startswith('late start'): return 'late start (order taken in o23)'
	if r['o24'].startswith('solved') or r['mesh'] + ' ' + r['cluster'] in ('gom_modx_27 15', 'gomsshuttl1 18'): return 'solved in o24: HintStart / twins (in main)'
	if re.search(r'wide solved', s): return 'solved: WideSearch (mesh-a2)'
	if 'from a sweep order solved (short' in s: return 'solved: short moves from the sweep order (mesh-a8)'
	if 'from a sweep order solved' in s: return 'solved: WideSearch from the sweep order (WideSweep on)'
	if 'wide' in s: return 'left: WideSearch' + (' + sweep + short' if 'a8 s' in s else '') + ' tried'
	if r['really_left'] == 'collision order only': return 'left: solved without the collision data only (HintStart left it)'
	if int(r['tris']) > 600: return 'left: over 600 faces (no WideSearch)'
	return 'left: not tried alone'
C = collections.Counter(); M = collections.defaultdict(list); by = collections.defaultdict(list)
for r in R:
	s = st(r); C[s] += 1; M[r['mesh']].append(s); by[s].append(r['mesh'] + ' ' + r['cluster'])
for k, v in sorted(C.items(), key=lambda kv: -kv[1]): print('%3d  %s: %s' % (v, k, ', '.join(by[k])))
done = [m for m, v in M.items() if all(x.startswith('solved') or x.startswith('late') for x in v)]
state = {r['mesh']: r['r24'] for r in R}
print('meshes with every list now solved:', len(done), ', '.join('%s (%s)' % (m, state[m]) for m in sorted(done)))
print('classes:', collections.Counter((r['cls8_class'].split(';')[0].split(' (')[0] or '-') for r in R).most_common())
print('classes of the lists left:', collections.Counter((r['cls8_class'].split(';')[0].split(' (')[0] or '-') for r in R if st(r).startswith('left')).most_common())
print('classes of the lists WideSearch solved:', collections.Counter((r['cls8_class'].split(';')[0].split(' (')[0] or '-') for r in R if 'Wide' in st(r) and st(r).startswith('solved')).most_common())
print('left with / without collision data:', collections.Counter(r['colldata'] for r in R if st(r).startswith('left')))
print('WideSearch solved, with / without collision data:', collections.Counter(r['colldata'] for r in R if st(r).startswith('solved: Wide')))
