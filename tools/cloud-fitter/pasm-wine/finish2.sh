#!/bin/bash
W=${W:-we11multi11}; WD=${WD:-/home/user/work/we11}; export W WD
v=$1; P=/home/user/pasm; M=$P/PasmFolders/Master/mettlearms_xb.mst
for i in $(seq 1 120); do sleep 5; [ -f $P/PasmFolders/Local/VIS/$W.vis ] && break; done
for i in $(seq 1 200); do [ -f $M ] && break; sleep 5; done; sleep 20; s=0; for i in $(seq 1 30); do n=$(stat -c %s.%Y $M); [ "$n" = "$s" ] && break; s=$n; sleep 6; done
DISPLAY=:5 import -window root $P/post-$v.png
rm -rf $P/bakes/$W/${R:-r3}-$v; mkdir -p $P/bakes/$W/${R:-r3}-$v && cp $M $P/bakes/$W/${R:-r3}-$v/ && mkdir -p $P/bakes/$W/${R:-r3}-$v/tga && for t in $P/PasmFolders/Local/LightMaps/$W/*.tga; do [ $(stat -c %s $t) -gt 1000 ] && cp $t $P/bakes/$W/${R:-r3}-$v/tga/; done; cd $P/bakes/$W/${R:-r3}-$v && \
UNPASM_LOCAL=- /home/user/build/lmtools/bin/Release/net8.0/lmtools list mettlearms_xb.mst | head -1 && \
UNPASM_LOCAL=- /home/user/build/lmtools/bin/Release/net8.0/lmtools lmcompare /home/user/work/retailxbox.mst mettlearms_xb.mst $W -export . >cmp.txt 2>&1
python3 /mnt/project-files/light-fitter-cloud/pasm-setup/lmv_score.py $W.lmv
