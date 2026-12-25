cd /d/unpasm-source/Output/meshwork/a3
M=/d/unpasm-source/Original_Sources/retailxbox.mst
E=../bm22/lmtools.exe
for v in base nofinalrestore nomtlsegjoint nomeshradwide nobigboxfar; do
  rm -rf t90_$v; mkdir t90_$v
  if [ $v = base ]; then F=""; else F="--$v"; fi
  ( time $E meshes $M t90_$v --flat --jobs 1 $F gormlftpoly ) > t90_$v.out 2>&1
done
echo ALLDONE >> t90_nobigboxfar.out
