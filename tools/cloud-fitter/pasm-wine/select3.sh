#!/bin/bash
# select W.aid and W.wld by keyboard (aid, csv, gt, wld rows): type-ahead aid, ctrl+Down x3, ctrl+space
W=${W:-we09multi09}; P=/home/user/pasm; export DISPLAY=:5
xdotool mousemove 420 310 click 1; sleep 0.5; xdotool key End; sleep 0.8; xdotool type --delay 150 "$W.a"; sleep 1.5
for i in 1 2 3; do xdotool key ctrl+Down; sleep 0.4; done; xdotool key ctrl+space; sleep 1
import -window root $P/sel.png
