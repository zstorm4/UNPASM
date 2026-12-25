# chk2.sh <folder> <world>: lists wrong (count by texture), charts, averages of whole worlds
cd /d/unpasm-source/Output/meshwork/w4n; D=$1; w=$2; mkdir -p wl/$D; R=/d/unpasm-source/Original_Sources/retailxbox.mst; [ -s $D/$w.aid ] || cp wh_t/$w.aid $D/; cp $D/$w.aid wl/$D/
../w1/i11/lmtools.exe walklists $R $D wl/$D $w -wld > wl/$D/$w.log 2>&1; grep "lists:" wl/$D/$w.log | cut -c1-120; echo "not right: $(awk -F'\t' '$7==0{printf "%s:%s_%s(%s) ", $2,$3,$4,$5}' wl/$D/$w.tsv | cut -c1-${W:-700})"
./b2/lmtools.exe lmpack wl/$D/$w.wld -check $R $w | grep "all vol"; ./b2/lmtools.exe lmjoint $R wl/$D $w -offs | grep "off \|averages retail's in" | grep -v segm | cut -c1-60 | tr '\n' ';'; echo; ../w1/i11/lmtools.exe wldkeys $R $D $w | tail -1
