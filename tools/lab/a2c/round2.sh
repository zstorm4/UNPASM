# round2.sh <tag> <APE folder> <tag before> : that folder compiled once (normal run), compared with retail by masked2.py (norm_<tag>.tsv),
# fine2.py, and the meshes gained and lost against norm_<tag before>.tsv.  Worker 2 must be set up first (busy file, Local moved aside).
cd /d/unpasm-source/Output/meshwork/a2c; T=$1
bash setlocal.sh "$2" > /dev/null && bash mbuild.sh $T > mbuild_$T.out 2>&1; tail -1 mbuild_$T.out; grep -ci "error" pasm_$T.txt
bash rawcmp.sh $T | tr '\n' ' '; ../b0/lmtools.exe secdump raw_$T sec_$T.tsv; echo
py -I masked2.py $T > masked2_$T.txt; cp msk_$T.tsv norm_$T.tsv; head -4 masked2_$T.txt
py -I fine2.py $T > fine2_$T.txt
py -I - $T $3 <<'PY'
import sys
def ld(t): return {l.split('\t')[0]: l.rstrip('\n').split('\t')[1] for l in open('norm_%s.tsv' % t)}
a = ld(sys.argv[2]); b = ld(sys.argv[1]); ok = ('EXACT', 'MEM')
g = sorted(n for n in b if b[n] in ok and a.get(n) not in ok); l = sorted(n for n in a if a[n] in ok and b.get(n) not in ok)
print('masked-equal %d (before %d); gained %d: %s' % (sum(v in ok for v in b.values()), sum(v in ok for v in a.values()), len(g), ' '.join(g)))
print('lost %d: %s' % (len(l), ' '.join('%s(%s)' % (n, b.get(n)) for n in l)))
print('SIZE -> not SIZE %d, not SIZE -> SIZE: %s' % (sum(1 for n in a if a[n] == 'SIZE' and b.get(n) != 'SIZE'), ' '.join(n for n in b if b[n] == 'SIZE' and a.get(n) != 'SIZE')))
PY
