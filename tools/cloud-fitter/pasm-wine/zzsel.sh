#!/bin/bash
P=/home/user/pasm; export DISPLAY=:5
xdotool mousemove 420 310 click 1; sleep 0.5; xdotool key End; sleep 0.8; xdotool type --delay 120 "zza0016.a"; sleep 1.2
xdotool key shift+End; sleep 1
import -window root $P/zzsel.png
