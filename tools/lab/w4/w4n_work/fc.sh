# fc.sh <folder of whole worlds> <world>: lists, charts by volume (no pasm)
cd /d/unpasm-source/Output/meshwork/w4n; X=${X:-../w1/i11}/lmtools.exe; R=/d/unpasm-source/Original_Sources/retailxbox.mst; D=$1; w=$2; O=wl/f_$D; mkdir -p $O
$X walklists $R $D $O $w -wld > $O/$w.log 2>&1; grep "lists:\|materials as" $O/$w.log | cut -c1-170; echo "not right: $(awk -F'\t' '$7==0{printf "%s:%s_%s(%s) ", $2,$3,$4,$5}' $O/$w.tsv | cut -c1-900)"
$X lmpack $O/$w.wld -check $R $w > $O/$w.lp 2>&1; grep "vol" $O/$w.lp | grep -v " 0 of 0" | cut -c1-90
cp $D/$w.aid $O/; ./b1/lmtools.exe lmjoint $R $O $w -offs | cut -c1-400
