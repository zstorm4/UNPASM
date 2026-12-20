# pick.py <bake dir> <ldump> <search out> <channel|s> <top N> <data file> <out data file>
# Applies the best N fitted-lamp changes from tuner8.py (channel s: <out>.rep, intensity) or tuner9.py
# (channel 0/1/2: <out>.ch.json, that colour component) to a data file. Retail's own lamps are left alone,
# and so is any lamp that reaches a texel at pasm's brightness cap (any channel >= 250 in the bake's
# uncompressed lightmaps, widened by 2 texels): the searches don't model the cap (a colour longer than 2
# is scaled down to length 2), so a change there moves the other channels too.
# Only the lamp lines that change are written; everything else is copied from <data file>.
import sys, json, math, collections, numpy as np
from PIL import Image
bake, ld, srch, ch, top, dataf, outf = sys.argv[1:8]; top = int(top)
sat = {}
for n in ['0016', '0026', '0036', '0046']:
    a = np.array(Image.open(f'{bake}/tga/{n}multi06.tga').convert('RGB')).astype(int); s = a.max(2) >= 250; d = s.copy()
    for dy in range(-2, 3):
        for dx in range(-2, 3): d |= np.roll(np.roll(s, dy, 0), dx, 1)
    sat[n + 'multi06'] = d
f = open(ld); names = f.readline().split()[2:]; hit = collections.Counter()
for L in f:
    a = L.split(); m = a[0]
    if m not in sat or int(a[1]) < 0 or not sat[m][int(a[2]), int(a[1])]: continue
    for t in a[6:]:
        n, val = t.split(':')
        if n == 'sky' or names[int(n)].startswith('q'): continue
        if max(abs(float(q)) for q in val.split('/')) >= 1: hit[names[int(n)]] += 1
g = json.load(open(srch + '.gain.json'))
if ch == 's': chg = {l.split()[0]: math.exp(float(l.split()[1].split('=')[1])) for l in open(srch + '.rep') if l.strip()}
else: chg = {k: 1 + v for k, v in json.load(open(srch + '.ch.json')).items()}
keep = [n for n in sorted(chg, key=lambda n: -max(g[n].values())) if n.startswith(('lmfit', 'lmnew')) and hit[n] == 0][:top]
L = open(dataf).read().split('\n')
for i, l in enumerate(L):
    t = l.split(' ')
    if t[0] not in keep: continue
    if ch == 's': t[12] = '%.6g' % (float(t[12]) * chg[t[0]])
    else:
        c = [float(t[9]), float(t[10]), float(t[11])]; it = float(t[12]); c[int(ch)] *= chg[t[0]]; mx = max(c)
        if mx > 1: c = [x / mx for x in c]; it *= mx
        t[9], t[10], t[11] = ['%.4g' % x for x in c]; t[12] = '%.6g' % it
    L[i] = ' '.join(t)
open(outf, 'w').write('\n'.join(L)); print(len(keep), 'lamps changed')
