# bake2.sh <tag> <source dir> <world>... (up to 5): worker 3 bakes the sources under the worlds' own names; its Local's files and its master are put back after
T=$1; D=$2; shift 2; N=3; . /d/unpasm-source/Code/tools/inst/wenv.sh; cd /d/unpasm-source/Output/meshwork/a3w; B=$I/work/a3_$T; mkdir -p $B
[ $# -le 5 ] || { echo "more than 5"; exit 1; }; tasklist | grep -i "^pasmw3" && { echo "running: stop"; exit 1; }; [ -e $I/busy ] && { echo busy; exit 1; }; cmp -s "$LIVE" $CLEAN || { echo "master not clean"; exit 1; }
[ $(df --output=avail -BG /d | tail -1 | tr -dc 0-9) -gt 20 ] || { echo "disk"; exit 1; }
echo "a3 $T" > $I/busy; put() { for w in "$@"; do cp -p $B/$w.wld $B/$w.aid $O/; done; }
for w in "$@"; do cp -p $O/$w.wld $O/$w.aid $B/ || exit 1; done; for w in "$@"; do cp $D/$w.wld $D/$w.aid $O/; touch $O/$w.wld $O/$w.aid; done
P=$(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1 | grep "^  \.wld"); echo "pending: $P"
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w3/pasmw3.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w3' -PassThru).Id" | tr -d '\r'); echo "pid $PID $(date +%T)"; sleep 10
powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 3 -EmptyBakeFolders -TimeoutMinutes 240 > $S/build_$T.log 2>&1
grep "pasm done\|worlds baked\|errors\|report" $S/build_$T.log
if grep -q "pasm done" $S/build_$T.log; then powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { 'did not close' } }"
cp -p "$LIVE" $S/snap_$T.mst && cp -p $CLEAN "$LIVE" && cmp "$LIVE" $CLEAN && put "$@" && rm -f $I/busy && echo "put back"; else echo "NOT DONE: left as it is, busy kept"; fi
echo "BAKE_DONE $(date +%T)"
