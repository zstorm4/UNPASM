#!/bin/bash
# swap.sh <tag> <folder of changed files> <tag before>: those files over worker 2's Local as it stands, one incremental build on its master, compared with retail.
# Refuses more changed meshes pending than files given.
cd /d/unpasm-source/Output/meshwork/a2c || exit 1; T=$1; P=/d/unpasm-source/Instances/w2/PasmFolders
powershell -NoProfile -Command "if( Get-Process pasmw2 -ErrorAction SilentlyContinue ) { exit 1 }" || { echo "pasmw2 running: stop"; exit 1; }
[ -f /d/unpasm-source/Instances/w2/busy ] && [ -d $P/Local_before_mesh ] || { echo "not in mesh setup"; exit 1; }
for f in $2/*; do cp "$f" $P/Local/APE/; done; touch $(ls $2 | sed "s#^#$P/Local/APE/#")
rm -f $P/Local/LightMaps/* $P/Local/VIS/*
py -I /d/unpasm-source/Code/tools/pasm_pending.py $P/xboxmst/mettlearms_xb.mst $P/Local > pend_$T.txt 2>&1; tail -12 pend_$T.txt
[ "$4" = check ] && exit 0
bash mbuild.sh $T > mbuild_$T.out 2>&1; cat mbuild_$T.out; echo "pasm errors: $(grep -ci error pasm_$T.txt)"
[ -f m_$T.mst ] || exit 1
bash rawcmp.sh $T | tr '\n' ' '; ../b0/lmtools.exe secdump raw_$T sec_$T.tsv; echo
py -I masked2.py $T > masked2_$T.txt; cp msk_$T.tsv norm_$T.tsv; head -4 masked2_$T.txt; py -I fine2.py $T > fine2_$T.txt
py -I - $T $3 <<'PY'
import sys
def ld(t): return {l.split('\t')[0]: l.rstrip('\n').split('\t')[1] for l in open('norm_%s.tsv' % t)}
a = ld(sys.argv[2]); b = ld(sys.argv[1]); ok = ('EXACT', 'MEM')
g = sorted(n for n in b if b[n] in ok and a.get(n) not in ok); l = sorted(n for n in a if a[n] in ok and b.get(n) not in ok)
print('masked-equal %d (before %d); gained %d: %s' % (sum(v in ok for v in b.values()), sum(v in ok for v in a.values()), len(g), ' '.join(g)))
print('lost %d: %s' % (len(l), ' '.join('%s(%s)' % (n, b.get(n)) for n in l)))
print('SIZE -> not SIZE %d, not SIZE -> SIZE: %s' % (sum(1 for n in a if a[n] == 'SIZE' and b.get(n) != 'SIZE'), ' '.join(n for n in b if b[n] == 'SIZE' and a.get(n) != 'SIZE')))
PY
