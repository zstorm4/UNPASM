#!/bin/bash
# bake.sh <tag> <copy>=<source> ... : worker 2 bakes up to 5 copies of we06 in a fresh pasmw2; second compile with a touch (.vis list), then no-touch compiles until lmstale is current; snapshot; clean master back.
T=$1; shift; N=2; . /d/unpasm-source/Code/tools/inst/wenv.sh; ST=/d/unpasm-source/Output/meshwork/w2g/work/lmstale.py; L6=/d/unpasm-source/Output/meshwork/L6; cd $L6
grep -q L6 $I/busy || { echo "worker 2 not mine"; exit 1; }; [ $# -le 5 ] || exit 1; tasklist | grep -i "^pasmw2" && { echo "pasmw2 running: stop"; exit 1; }; cmp -s "$LIVE" $CLEAN || { echo "master not clean"; exit 1; }
[ $(df --output=avail -BG /d | tail -1 | tr -dc 0-9) -gt 15 ] || { echo disk; exit 1; }
C=""; for a in "$@"; do c=${a%%=*}; s=${a#*=}; if [ $c = we06multi06 ]; then mkdir -p $I/work/L6own; cp -p $O/$c.wld $O/$c.aid $I/work/L6own/ || exit 1; else [ -e $O/$c.wld ] && { echo "$c there already"; exit 1; }; fi; cp $s.wld $O/$c.wld && cp $s.aid $O/$c.aid || exit 1; touch $O/$c.wld $O/$c.aid; C="$C $c"; done
echo "pending: $(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1 | grep "^  \.wld")"
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w2/pasmw2.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w2' -PassThru).Id" | tr -d '\r'); echo "pid $PID $(date +%T)"; sleep 10
bld() { powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 2 $2 -TimeoutMinutes 240 > $S/build_L6$T$1.log 2>&1; grep "pasm done\|worlds baked\|errors\|report" $S/build_L6$T$1.log; grep -q "pasm done" $S/build_L6$T$1.log && tasklist | grep -q "pasmw2"; }
stale() { for c in $C; do echo "lmstale $1 $c: $(py -I $ST "$(cygpath -w $LIVE)" "$(cygpath -w $O)" $c 2>&1 | tail -1)"; done; }
ok=0; if bld a -EmptyBakeFolders; then stale first; mkdir -p tga_$T; find $O/LightMaps -name "0*.tga" -size +20k -exec cp {} tga_$T/ \; ; echo "no-touch compile"; if bld c ""; then stale "after no-touch"; for c in $C; do touch $O/$c.wld $O/$c.aid; done; echo "second compile (touch)"; if bld b ""; then stale "after touch"; ok=1; fi; fi; fi
if [ $ok = 1 ]; then cp -p "$LIVE" $S/snap_L6$T.mst; powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { 'did not close' } }"
 cp -p $CLEAN "$LIVE" && cmp "$LIVE" $CLEAN && echo "clean master back"; mkdir -p $I/copies/L6$T; for c in $C; do mv $O/$c.wld $O/$c.aid $I/copies/L6$T/; [ $c = we06multi06 ] && cp -p $I/work/L6own/$c.wld $I/work/L6own/$c.aid $O/ && echo "own source back"; done; else echo "NOT DONE: left as it is"; fi
echo "BAKE_DONE $(date +%T)"
