#!/bin/bash
# bake.sh <tag> <copy>=<source name in src> ... (max 5): worker 3 bakes copies of we01 -> snaps/<tag>.mst (second compile until lmstale reads 0 old or missing), clean master and Local put back, its pasm closed.
export N=3; . /d/unpasm-source/Code/tools/inst/wenv.sh; cd /d/unpasm-source/Output/meshwork/L1; T=$1; shift; mkdir -p snaps logs; [ $# -le 5 ] || exit 1
grep -q "^L1 " $I/busy || { echo "busy is not mine: stop"; exit 1; }; [ -e snaps/$T.mst ] && { echo "$T exists"; exit 1; }; tasklist | grep -i "^pasmw3" && { echo "pasmw3 runs: stop"; exit 1; }
cmp -s "$LIVE" $CLEAN || { echo "master not clean: stop"; exit 1; }; [ $(df --output=avail -BG /d | tail -1 | tr -dc 0-9) -gt 15 ] || { echo "disk"; exit 1; }
C=""; for a in "$@"; do c=${a%%=*}; s=${a#*=}; [ ${#c} -le 11 ] && [ ! -e $O/$c.wld ] && [ -s src/$s.wld ] || { echo "bad $a"; exit 1; }; C="$C $c"; done
rm -rf $O/LightMaps/* $O/VIS/*; for a in "$@"; do c=${a%%=*}; s=${a#*=}; cp src/$s.wld $O/$c.wld; cp src/$s.aid $O/$c.aid; done
echo "pending: $(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1 | grep "^  \.\|not same:" | tr '\n' ' ')"
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w3/pasmw3.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w3' -PassThru).Id" | tr -d '\r'); echo "pid $PID $(date +%T)"; sleep 10
bld() { powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 3 $2 -TimeoutMinutes 240 > logs/build_$T$1.log 2>&1; grep "pasm done\|worlds baked\|errors\|report\|waiting" logs/build_$T$1.log; grep -q "pasm done" logs/build_$T$1.log; }
stale() { cp -p "$LIVE" snaps/$T.tmp; py -I /d/unpasm-source/Output/meshwork/w2g/work/lmstale.py snaps/$T.tmp $O $C; }
ok=0; if bld a -EmptyBakeFolders; then L=$(stale); echo "first: $L"; for i in b c; do bld $i ""; L=$(stale); echo "again: $L"; echo "$L" | grep -q "missing 0" && ! echo "$L" | grep -q "current 0 " && { ok=1; break; }; done; fi
powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 20000 ) ) { 'did not close' } }"
if [ $ok = 1 ]; then mv snaps/$T.tmp snaps/$T.mst; for c in $C; do rm -f $O/$c.wld $O/$c.aid; done; cp -p $CLEAN "$LIVE" && cmp "$LIVE" $CLEAN && echo "put back"; else echo "NOT DONE: left as it is"; fi
echo "BAKE_DONE $T $(date +%T)"
