cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=/d/unpasm-source/Output/lmplace/src
./b11/lmtools.exe wldkinds $R $S -direct -out d2 > work/d2.out 2>&1
cp -p $S/*.aid d2/
./b11/lmtools.exe wldkinds $R d2 -strips work/st_d2.tsv > work/st_d2.out 2>&1
./b11/lmtools.exe wldkinds $R d2 -forecast > work/fc_d2.txt 2>&1
for f in d2/*.wld; do w=$(basename $f .wld); echo "$w|$(./b11/lmtools.exe lmpack $f -check $R $w 2>&1 | grep 'all vol' | sed 's/all volumes: //;s/ triangles.*//')"; done > work/lp_d2.txt
