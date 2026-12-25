# wsplit.py <dir of raw .wld entries> <out dir> : every volume mesh of every compiled world as <world>_vNNN.ape (for `lmtools secdump`)
import sys, os, struct, glob
src, out = sys.argv[1], sys.argv[2]; os.makedirs(out, exist_ok=True)
for f in sorted(glob.glob(os.path.join(src, '*.wld'))):
	a = open(f, 'rb').read(); w = os.path.basename(f)[:-4]
	n, po, ps = struct.unpack_from('<3I', a, 4)
	for i in range(n):
		o = struct.unpack_from('<I', a, po + 4 * i)[0]; s = struct.unpack_from('<I', a, ps + 4 * i)[0]
		open(os.path.join(out, '%s_v%03d.ape' % (w, i)), 'wb').write(a[o:o+s])
