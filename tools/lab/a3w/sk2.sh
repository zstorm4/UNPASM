cd /d/unpasm-source/Output/meshwork/a3w; W="we_1victory webccolis01 webccolis02 wecffacty01 wecrruins02"; A=""; for w in $W; do A="$A $w=$w"; done
bash work/score2.sh snaps/snap_k02.mst k02 $A > work/sc_k02.txt 2>&1
cp -p /d/unpasm-source/Instances/w3/builds/snap_none 2>/dev/null; bash work/score2.sh /d/unpasm-source/Output/wldbytes/live.mst klive $A > work/sc_klive.txt 2>&1; echo SCORED
