cd /d/unpasm-source/Output/meshwork/a3w
UNPASM_STORE='D:\unpasm-source\Output\meshwork\a3w\gate58\data' ../bm42/lmtools.exe worlds /d/unpasm-source/Original_Sources/retailxbox.mst gate58/src2 --recover > gate58/recover2.out 2>&1; grep ^unpasm gate58/recover2.out
n=0; for f in gate58/src2/*.wld gate58/src2/*.aid; do b=$(basename $f); cmp -s $f gate58/src/$b && n=$((n+1)) || echo "differs $b"; done; echo "same $n"; echo REGEN_DONE
