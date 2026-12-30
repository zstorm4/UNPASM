#!/bin/bash
# round.sh <from> <to> [scene file for the scores]: one round of the source-order search on a world.
#   1 ownall: which triangle pairs have to change places, and which have to stay   2 ordsolve GREEDY: the nearest order of each source material that meets them all and
#   leaves every compiled list and the lightmap layout as they are   3 builds it, checks every compiled list, scores it. A pair "S <material> <first> <second> <bytes>" from ords
#   (first has to come before second) goes in <from>'s extra.txt.
# Needs: W world, D work folder (st-<v>/<W>.txt data file, v/<v>/ results), SIM solver folder (with ownall charts cnt), LIGHTS the solver's lamp list (light-map-only lamps first),
#   MST retail master, STORE_MST the master the worlds are rebuilt from, LAB lmtools with ordsolve, LT lmtools, LOCAL pasm's Local folder (texture opacities)
set -e; a=$1; b=$2; V=$D/v; export UNPASM_LOCAL=- CHARTS=$V/$a/charts.txt; T=$(cd "$(dirname "$0")" && pwd); mkdir -p $V/$a $V/$b/raw $V/$b/out $V/$b/cut $D/st-$b
cd $SIM; ./charts $V/$a/scene.bin > $CHARTS; ./ownall $V/$a/scene.bin $LIGHTS $D/solve/base/$W.aid $D/solve/ret $V/$a/con.txt | tail -1; awk '$3 < 0' $V/$a/con.txt; [ -f $V/$a/extra.txt ] && cat $V/$a/extra.txt >> $V/$a/con.txt
rm -rf $V/$a/ord; mkdir -p $V/$a/ord; $LAB ordsolve $MST $W $V/$a/out/$W.wld $V/$a/con.txt $V/$a/ord/x 0 | grep '^material' | grep ':-' | awk '{print $2}' | sort -u > $V/$a/ord/mats.txt || true; rm -f $V/$a/ord/x
one() { m=$1; for lay in "" 1; do rm -f $V/$a/ord/$m.ord; ( [ -n "$lay" ] && export NOLAY=1; GREEDY=1 timeout 100 $LAB ordsolve $MST $W $V/$a/out/$W.wld $V/$a/con.txt $V/$a/ord/$m.ord 1 $m | grep -v '^pair' > $V/$a/ord/$m.log ) || true; [ -f $V/$a/ord/$m.ord ] && return; done; }
export -f one; export V a; xargs -P 4 -I{} bash -c 'one {}' < $V/$a/ord/mats.txt; for m in $(cat $V/$a/ord/mats.txt); do cut -c1-250 $V/$a/ord/$m.log | head -8; done; cat $V/$a/ord/*.ord > $V/$a/ord/orders.txt
python3 $T/putord.py $D/st-$a/$W.txt $V/$a/ord/orders.txt $D/st-$b/$W.txt | tr '\n' ';'; echo
UNPASM_STORE=$D/st-$b $LT worlds $STORE_MST $V/$b/raw $W --recover | tail -1 | cut -c1-60; cp $V/$b/raw/$W.wld $V/$b/raw/$W.aid $V/$b/out/
$LT walklists $MST $V/$b/out $V/$b/cut $W -wld | grep 'lists:' | cut -c1-200; UNPASM_LOCAL=$LOCAL $LAB lmscene $MST $W $V/$b/cut/$W.wld $V/$b/out/$W.wld $V/$b/scene.bin | tail -1 | cut -c1-60; ./cnt $V/$b/scene.bin $D/solve/base/$W.aid $D/solve/ret $LIGHTS
