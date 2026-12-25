import sys, struct
exec(open('masked2.py').read().split("out = open")[0].replace("tags = sys.argv[1:]; ", ""))
n = sys.argv[1]; V = int(sys.argv[2]) if len(sys.argv) > 2 else 0
a = open('ret_raw/%s.ape' % n, 'rb').read(); b = open('a4/vo/o/%s.ape' % n, 'rb').read()
secs = sorted((o, bb, k) for k, o, bb in R[n] if k != 'file'); vbs = []
for o, bb, k in secs:
	if k == 'vertex buffer':
		cnt, st = struct.unpack_from('<IH', a, o + 8); vo = struct.unpack_from('<I', a, o + 44)[0]; vbs.append((vo, cnt, st))
vo, cnt, st = vbs[V]
ob = sorted(int(l.split('\t')[2]) for l in open('a4/vo/o_sec.tsv') if l.startswith(n + '\t') and l.split('\t')[1] == 'vertex buffer')[V]
vb2 = struct.unpack_from('<I', b, ob + 44)[0]
ra = [a[vo + j * st: vo + (j + 1) * st] for j in range(cnt)]; rb = [b[vb2 + j * st: vb2 + (j + 1) * st] for j in range(cnt)]
pos = {}
for j, x in enumerate(rb): pos.setdefault(x, []).append(j)
m = [pos[x].pop(0) for x in ra]
print(' '.join('%d' % (m[j] - j) for j in range(min(cnt, int(sys.argv[3]) if len(sys.argv) > 3 else 80))))
