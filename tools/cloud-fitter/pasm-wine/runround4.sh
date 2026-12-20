#!/bin/bash
# like runround2 but keyboard selection (select3.sh) and pixel check of aid row y521, csv y535, wld y563
W=${W:-we09multi09}; WD=${WD:-/home/user/work/we09}; export W WD
export R=$1; shift; P=/home/user/pasm; export DISPLAY=:5
for v in "$@"; do
  ok=0
  for try in 1 2 3; do
    $P/prep3.sh $v >/dev/null
    sel=$(python3 /home/user/pasm/selcheck.py $P/sel.png)
    echo "$v try $try sel=$sel"
    [ "$sel" = ok ] && { ok=1; break; }
    sleep 20
  done
  [ $ok = 1 ] || { echo "$v selection failed"; continue; }
  cmp -s $P/PasmFolders/Local/$W.wld $WD/$R/$v/out/$W.wld || { echo "$v local wld mismatch"; continue; }
  xdotool mousemove 847 664 click 1; sleep 3
  $P/finish2.sh $v
  ls $P/PasmFolders/Local/LightMaps/$W | wc -l
done
