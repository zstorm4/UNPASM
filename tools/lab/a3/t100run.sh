cd /d/unpasm-source/Output/meshwork/a3
M=/d/unpasm-source/Original_Sources/retailxbox.mst
E=../bm24/lmtools.exe
v=$1
rm -rf t100_$v; mkdir t100_$v
if [ $v = base ]; then F=""; else F="--$v"; fi
( time $E meshes $M t100_$v --flat --jobs 1 $F grdsslosh00 grdsslosh01 ) > t100_$v.out 2>&1
echo ALLDONE >> t100_$v.out
