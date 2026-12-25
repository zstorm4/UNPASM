# s.sh <world> <siblings> <tag> : one.sh's checks, short: the lists not right, charts by volume, averages (env B base folder, KINDS CHAINS OBJ)
cd /d/unpasm-source/Output/meshwork/w3m; w=$1; D=$3; mkdir -p $D wl/$D; cp d7/$w.aid $D; cp d7/$w.aid wl/$D; R=/d/unpasm-source/Original_Sources/retailxbox.mst
if [ -n "$2" ]; then py -I py/sib4.py ${B:-wh_t}/$w.wld "$2" - - $D/$w.wld ${FAR:-60} | tail -1; else [ "${B:-wh_t}" = $D ] || cp ${B:-wh_t}/$w.wld $D/; fi
../w1/i11/lmtools.exe walklists $R $D wl/$D $w -wld > wl/$D/$w.log 2>&1; grep "lists:" wl/$D/$w.log | cut -c1-90; echo "BAD $(awk -F'\t' '$7==0{printf "%s:%s_%s(%s) ", $2,$3,$4,$5}' wl/$D/$w.tsv)"
../w1/i11/lmtools.exe lmpack wl/$D/$w.wld -check $R $w | grep "vol" | grep -v " 0 triangles" | sed 's/, page.*master:/;/' | cut -c1-110
./b1/lmtools.exe lmjoint $R wl/$D $w -offs | grep -v segments | sed 's/  off/ off/' | cut -c1-60 | tr '\n' ';'; echo
