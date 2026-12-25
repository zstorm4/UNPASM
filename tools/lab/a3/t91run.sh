cd /d/unpasm-source/Output/meshwork/a3
M=/d/unpasm-source/Original_Sources/retailxbox.mst
for v in base nofinalrestore; do
  rm -rf t91_$v; mkdir t91_$v
  if [ $v = base ]; then F=""; else F="--$v"; fi
  UNPASM_SEGDIAG=1 UNPASM_JOINTDIAG=1 ./b137/lmtools.exe meshes $M t91_$v --flat --jobs 1 $F gormlftpoly > t91_$v.out 2>&1
done
echo ALLDONE >> t91_nofinalrestore.out
