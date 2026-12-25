# bake2.sh <tag> <source dir> <world>... (up to 5): worker 3 bakes the sources under the worlds' own names; its Local's files and its master are put back after
T=$1; D=$2; shift 2; N=2; . /d/unpasm-source/Code/tools/inst/wenv.sh; cd /d/unpasm-source/Output/meshwork/w3m; B=$I/work/w3m_$T; mkdir -p $B
[ $# -le 5 ] || { echo "more than 5"; exit 1; }; tasklist | grep -i "^pasmw2" && { echo "running: stop"; exit 1; }; [ -e $I/busy ] && { echo busy; exit 1; }; cmp -s "$LIVE" $CLEAN || { echo "master not clean"; exit 1; }
[ $(df --output=avail -BG /d | tail -1 | tr -dc 0-9) -gt 20 ] || { echo "disk"; exit 1; }
echo "w3m $T" > $I/busy; put() { for w in "$@"; do cp -p $B/$w.wld $B/$w.aid $O/; done; }
for w in "$@"; do cp -p $O/$w.wld $O/$w.aid $B/ || exit 1; done; for w in "$@"; do cp $D/$w.wld $D/$w.aid $O/; touch $O/$w.wld $O/$w.aid; done
P=$(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1 | grep "^  \.wld"); echo "pending: $P"
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w2/pasmw2.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w2' -PassThru).Id" | tr -d '\r'); echo "pid $PID $(date +%T)"; sleep 10
powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 2 -EmptyBakeFolders -TimeoutMinutes 240 > $S/build_w3m$T.log 2>&1
grep "pasm done\|worlds baked\|errors\|report" $S/build_w3m$T.log
# (retail compiled some worlds a second time from an up-to-date .vis: WORLD_BRIEF, Install steps)
X2=""; for w in "$@"; do case " we03multi03 we06multi06 we07multi07 " in *" $w "*) X2="$X2 $w";; esac; done
# (every world: the first compile leaves its old 8x8 lightmaps in the master, WORLD_BRIEF Install steps; the .vis worlds are touched as well)
if grep -q "pasm done" $S/build_w3m$T.log; then for w in $X2; do touch $O/$w.wld $O/$w.aid; done
powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 2 -TimeoutMinutes 60 > $S/build_w3m${T}_2.log 2>&1; echo "second compile:"; grep "pasm done\|worlds baked\|errors\|report" $S/build_w3m${T}_2.log
grep -q "pasm done" $S/build_w3m${T}_2.log || { echo "second compile NOT DONE: left as it is"; echo "BAKE_DONE $(date +%T)"; exit 1; }; fi
if grep -q "pasm done" $S/build_w3m$T.log; then powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { 'did not close' } }"
py -I ../w2g/work/lmstale.py "$LIVE" $O "$@"; cp -p "$LIVE" $S/snap_w3m$T.mst && cp -p $CLEAN "$LIVE" && cmp "$LIVE" $CLEAN && put "$@" && rm -f $I/busy && echo "put back"; else echo "NOT DONE: left as it is, busy kept"; fi
echo "BAKE_DONE $(date +%T)"
