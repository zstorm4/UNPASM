# mkdata.sh <build for -whole> <in> <tag> <world>... : the data files (the deployed lines, then alphas and walk), and the worlds the integrated build makes of them
cd /d/unpasm-source/Output/meshwork/w3m; B=$1; I=$2; T=$3; shift 3; R=/d/unpasm-source/Original_Sources/retailxbox.mst; X=${INT:-../w1/i13}; mkdir -p df_$T rf_$T al_$T
bash work/walk.sh wh_$T wk_$T "$@" | grep "walk made\|volumes;" | cut -c1-420
../w5/e4/lmtools.exe clipalpha $R wh_$T al_$T "$@" | tail -20 | cut -c1-200
for w in "$@"; do if [ -s al_$T/$w.txt ]; then ./y41/lmtools.exe lmjoint -unalpha wh_$T/$w.wld al_$T/$w.txt; bash work/walk.sh wh_$T wk_$T $w > /dev/null; fi; done
for w in "$@"; do sed 's/\r$//' data/$w.txt > df_$T/$w.txt; [ -s al_$T/$w.txt ] && cat al_$T/$w.txt >> df_$T/$w.txt; grep -v "^#! walk alpha" wk_$T/Walk/$w.txt >> df_$T/$w.txt; done
for w in "$@"; do py -I py/alcor.py df_$T/$w.txt; done
UNPASM_STORE="$(cygpath -w $PWD/df_$T)" $X/lmtools.exe worlds $R rf_$T "$@" --recover > work/rf_$T.out 2>&1; grep "walk:\|unpasm:" work/rf_$T.out | cut -c1-300
for w in "$@"; do cmp rf_$T/$w.wld wk_$T/$w.wld && echo "$w as the walk's"; done
