cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=/d/unpasm-source/Output/lmplace/src
./b6/lmtools.exe wldkinds $R $S -forecast > work/fc_before.txt 2>&1
./b6/lmtools.exe wldkinds $R k4 -forecast > work/fc_k4.txt 2>&1
for f in $S/*.wld; do w=$(basename $f .wld); cp -p $S/$w.aid k4/
 a=$(./b6/lmtools.exe lmpack $f -check $R $w 2>&1 | grep 'all vol' | sed 's/all volumes: //;s/ triangles.*//'); b=$( [ -f k4/$w.wld ] && ./b6/lmtools.exe lmpack k4/$w.wld -check $R $w 2>&1 | grep 'all vol' | sed 's/all volumes: //;s/ triangles.*//')
 echo "$w|$a|$b"; done > work/lp.txt
