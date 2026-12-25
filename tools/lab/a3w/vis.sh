# vis.sh <tag> <source dir> <world>...: as bake2.sh, then the same worlds compiled a second time with their .vis and lightmaps kept (new file times, same bytes)
T=$1; D=$2; shift 2; N=3; . /d/unpasm-source/Code/tools/inst/wenv.sh; cd /d/unpasm-source/Output/meshwork/a3w; B=$I/work/a3_$T; mkdir -p $B
[ $# -le 5 ] || { echo "more than 5"; exit 1; }; tasklist | grep -i "^pasmw3" && { echo "running: stop"; exit 1; }; [ -e $I/busy ] && { echo busy; exit 1; }; cmp -s "$LIVE" $CLEAN || { echo "master not clean"; exit 1; }
[ $(df --output=avail -BG /d | tail -1 | tr -dc 0-9) -gt 20 ] || { echo "disk"; exit 1; }
echo "a3 $T" > $I/busy; put() { for w in "$@"; do cp -p $B/$w.wld $B/$w.aid $O/; done; }
for w in "$@"; do cp -p $O/$w.wld $O/$w.aid $B/ || exit 1; done; for w in "$@"; do cp $D/$w.wld $D/$w.aid $O/; touch $O/$w.wld $O/$w.aid; done
echo "pending: $(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1 | grep "^  \.wld")"
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w3/pasmw3.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w3' -PassThru).Id" | tr -d '\r'); echo "pid $PID $(date +%T)"; sleep 10
bld() { powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 3 $2 -TimeoutMinutes 240 > $S/build_$T$1.log 2>&1; grep "pasm done\|worlds baked\|errors\|report" $S/build_$T$1.log; grep -q "pasm done" $S/build_$T$1.log; }
ok=0; if bld a -EmptyBakeFolders; then cp -p "$LIVE" snaps/snap_${T}a.mst; ls $O/VIS $O/LightMaps | head -20
	for w in "$@"; do touch $O/$w.wld $O/$w.aid; done; echo "second pending: $(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1 | grep "^  \.")"
	if bld b ""; then cp -p "$LIVE" snaps/snap_${T}b.mst; ok=1; fi; fi
if [ $ok = 1 ]; then powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { 'did not close' } }"
cp -p $CLEAN "$LIVE" && cmp "$LIVE" $CLEAN && put "$@" && rm -f $I/busy && echo "put back"; else echo "NOT DONE: left as it is, busy kept"; fi
echo "BAKE_DONE $(date +%T)"
