cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=/d/unpasm-source/Output/lmplace/src; mkdir -p s2; : > work/s2.txt
for w in we10multi10 we06multi06 we09multi09 webccolis01 webccolis02 webccolis03 webccolis04 wewchold_01 wewzzombi01 wemccity_02 wewrresrch1; do cp -p $S/$w.aid s2/
 T0=$SECONDS; timeout 420 ./b12/lmtools.exe wldkinds $R $S $w -direct -search 400 -out s2 >> work/s2.txt 2>&1; echo "$w: $((SECONDS-T0)) s" >> work/s2.txt
 ./b12/lmtools.exe wldkinds $R s2 $w -strips work/st_s2_$w.tsv >> work/s2.txt; ./b12/lmtools.exe lmpack s2/$w.wld -check $R $w | grep "all vol" >> work/s2.txt; done
