# data.sh <build> <target dir> <out data dir> <world>... : data files with the exact orders in place of "#! order"; checked by a recover against the target
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; T=$2; O=$3; shift 3; R=/d/unpasm-source/Original_Sources/retailxbox.mst; mkdir -p $O.base $O base_$O rt_$O ln
for w in "$@"; do grep -v "^#! order " data/$w.txt | sed 's/\r$//' | grep -v "^#! kinds" > $O.base/$w.txt; echo "#! kinds direct" >> $O.base/$w.txt; done
UNPASM_STORE="$(cygpath -w $PWD/$O.base)" ./$B/lmtools.exe worlds $R base_$O "$@" --recover > work/base_$O.out 2>&1
for w in "$@"; do ./$B/lmtools.exe lmjoint $R $T $w -lines base_$O ln/$w.txt; cat $O.base/$w.txt ln/$w.txt > $O/$w.txt; done
UNPASM_STORE="$(cygpath -w $PWD/$O)" ./$B/lmtools.exe worlds $R rt_$O "$@" --recover > work/rt_$O.out 2>&1; grep "saved list" work/rt_$O.out | cut -c1-300
for w in "$@"; do cmp rt_$O/$w.wld $T/$w.wld && echo "$w: the target's bytes"; ls -la $O/$w.txt data/$w.txt | awk '{printf "%s ",$5}'; echo; done
