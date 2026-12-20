#!/bin/bash
W=${W:-we09multi09}; WD=${WD:-/home/user/work/we09}; export W WD
v=$1; P=/home/user/pasm; F=$P/PasmFolders; export DISPLAY=:5
rm -f $F/Master/mettlearms_xb.mst; rm -rf $F/Local/LightMaps/$W; rm -f $F/Local/VIS/$W.vis $F/Local/VIS/$W.bat
cp $WD/${R:-r3}/$v/out/$W.wld $F/Local/$W.wld; cp $WD/${R:-r3}/$v/out/$W.aid $F/Local/$W.aid; touch $F/Local/$W.wld $F/Local/$W.aid
xdotool mousemove 450 268 click 1; sleep 8
$P/waitscan.sh; sleep 3; $P/select3.sh
