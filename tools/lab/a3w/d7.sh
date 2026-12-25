cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=/d/unpasm-source/Output/lmplace/src
./b40/lmtools.exe wldkinds $R $S -direct -v -out d9 > work/d9.out 2>&1; cp -p $S/*.aid d9/
./b40/lmtools.exe wldkinds $R d9 -strips work/st_d9.tsv > work/st_d9.out 2>&1; py -I work/stsum.py work/st_d9.tsv
awk -F'\t' '$9==0 && $5>=12 && $7!=1 {k=($1~/multi/?"MP":"SP")($10==0?" no strips in retail":" strips"); c[k]++} END{for(k in c)print k,c[k]}' work/st_d9.tsv
for f in d9/*.wld; do w=$(basename $f .wld); echo "$w|$(./b40/lmtools.exe lmpack $f -check $R $w 2>&1 | grep 'all vol' | sed 's/all volumes: //;s/ triangles.*//')"; done > work/lp_d9.txt
join -t'|' <(sort work/lp_d4.txt) <(sort work/lp_d9.txt) | awk -F'|' '$2!=$3{print $1,$2,"->",$3}'; echo FINISHED
