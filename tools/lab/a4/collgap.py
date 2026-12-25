# collgap.py <mesh> <lo> <hi> : collision triangles whose corners all lie in VB 0's lo..hi, per leaf, retail beside r20
import sys, struct
def leaves(a):
	nt = a[69]; to = struct.unpack_from('<I', a, 124)[0]; out = []
	for t in range(nt):
		o = to + t * 68; nn = struct.unpack_from('<H', a, o + 6)[0]; no = struct.unpack_from('<I', a, o + 8)[0]
		for k in range(nn):
			m = no + k * 16; pk, td = struct.unpack_from('<II', a, m); ntri = struct.unpack_from('<H', a, m + 14)[0]
			if not pk: continue
			out.append(((t,k),[struct.unpack_from('<3H', a, td + i * 6) for i in range(ntri)]))
	return out
n, lo, hi = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
A=leaves(open('ret_raw/%s.ape' % n,'rb').read()); B=leaves(open('a4/vo/o/%s.ape' % n,'rb').read())
for (ka,ta),(kb,tb) in zip(A,B):
	sa=[t for t in ta if all(lo<=v<=hi for v in t)]; sb=[t for t in tb if all(lo<=v<=hi for v in t)]
	if sa or sb: print(ka, 'ret', sa); print(kb, 'r20', sb)
