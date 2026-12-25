cd /d/unpasm-source/Output/meshwork/a3
M=/d/unpasm-source/Original_Sources/retailxbox.mst
rm -rf t54 t55 t56; mkdir t54 t55 t56
./bm9c/lmtools.exe meshes $M t54 --flat --jobs 1 $(cat sample20.txt) gess_elifta > t54.out 2>&1
./b115/lmtools.exe meshes $M t55 --flat --jobs 1 $(cat sample20.txt) gess_elifta > t55.out 2>&1
./b115/lmtools.exe meshes $M t56 --flat --jobs 1 gess_elifta > t56.out 2>&1
echo t54 vs t55; for f in t54/APE/*; do cmp -s $f t55/APE/$(basename $f) || echo DIFF $(basename $f); done; ls t54/APE | wc -l
echo t53 t55 t56 gess; cmp t53/APE/gess_elifta.ape t55/APE/gess_elifta.ape; cmp t55/APE/gess_elifta.ape t56/APE/gess_elifta.ape; echo done
