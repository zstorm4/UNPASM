# mkdata_w.sh <folder of whole worlds> <tag> <world>... : walk lines, alphas and data files (df_<tag>), and the worlds the integrated build makes of them (rf_<tag>)
cd /d/unpasm-source/Output/meshwork/w4n; B=b1; I=$1; T=$2; shift 2; R=/d/unpasm-source/Original_Sources/retailxbox.mst; X=${INT:-../w1/i11}; mkdir -p df_$T rf_$T al_$T wh_$T
for w in "$@"; do cp $I/$w.wld $I/$w.aid wh_$T/; done
bash work/walk.sh wh_$T wk_$T "$@" | grep "walk made\|volumes;" | cut -c1-420
../w5/e4/lmtools.exe clipalpha $R wh_$T al_$T "$@" | tail -5 | cut -c1-200
for w in "$@"; do if [ -s al_$T/$w.txt ]; then ./$B/lmtools.exe lmjoint -unalpha wh_$T/$w.wld al_$T/$w.txt; bash work/walk.sh wh_$T wk_$T $w > /dev/null; fi; done
for w in "$@"; do sed 's/\r$//' data/$w.txt > df_$T/$w.txt; [ -s al_$T/$w.txt ] && cat al_$T/$w.txt >> df_$T/$w.txt; grep -v "^#! walk alpha" wk_$T/Walk/$w.txt >> df_$T/$w.txt; done
UNPASM_STORE="$(cygpath -w $PWD/df_$T)" $X/lmtools.exe worlds $R rf_$T "$@" --recover > work/rf_$T.out 2>&1; grep "walk:\|unpasm:" work/rf_$T.out | cut -c1-300
for w in "$@"; do cmp rf_$T/$w.wld wk_$T/$w.wld && echo "$w as the walk's"; done
for c in clipweld clipattr wldkeys; do ../w5/e4/lmtools.exe $c $R rf_$T "$@" 2>&1 | tail -4 | cut -c1-250; done
