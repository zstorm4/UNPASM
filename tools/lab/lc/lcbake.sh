# lcbake.sh <tag> <name>=<dir>/<file without extension>... (up to 5; one world and test copies of it): worker 1, fresh pasm.
# 1 compile with empty bake folders; 2 the VIS2 worlds touched (basis vectors as retail's); 3 no-touch compiles until lmstale reads
# old/missing 0 and current above 0 -> LC/snaps/<tag>.mst. Then pasm closed (own PID), Local and master put back.
VIS2=" wecdsneak01 wecrruins02 wedmmines03 wemccity_02 wemccity_03 wemccity_05 wessstatn01 wewjjourn02 wewrresrch4 wewtrace_01 "
T=$1; shift; N=1; . /d/unpasm-source/Code/tools/inst/wenv.sh; H=/d/unpasm-source/Output/meshwork/LC; cd $H; B=$H/bake/$T; mkdir -p snaps
[ $# -le 5 ] && [ $# -ge 1 ] || { echo "1 to 5 items"; exit 1; }; [ -e $B ] && { echo "tag $T taken"; exit 1; }; [ -e $I/busy ] && { echo "busy: $(cat $I/busy)"; exit 1; }
tasklist | grep -i "^pasmw1" && { echo "pasmw1 running: stop"; exit 1; }; cmp -s "$LIVE" $CLEAN || { echo "master not clean"; exit 1; }
[ $(df --output=avail -BG /d | tail -1 | tr -dc 0-9) -gt 15 ] || { echo "disk"; exit 1; }
[ "$(for a in "$@"; do c=${a%%=*}; echo ${c:3}; done | sort | uniq -d)" = "" ] || { echo "names alike from the 4th character"; exit 1; }
for a in "$@"; do c=${a%%=*}; [ ${#c} -le 11 ] && [ -s ${a#*=}.wld ] && [ -s ${a#*=}.aid ] || { echo "bad item $a"; exit 1; }; done
echo "LC $T $(date +%T)" > $I/busy; mkdir -p $B; NEW=""; NAMES=""
# TEX="<path under TGA>=<file>|..." : textures of the worker's Local swapped (or added) for this build only, put back after
texin() { [ -z "$TEX" ] && return; echo "$TEX" | tr '|' '\n' > $B/tex.txt; while IFS='=' read -r p f; do q="$O/TGA/$p"; if [ -e "$q" ]; then mkdir -p "$B/tex/$(dirname "$p")"; cp -p "$q" "$B/tex/$p"; fi; cp "$f" "$q" && touch "$q" && echo "texture $p <- $f"; done < $B/tex.txt; }
texback() { [ -z "$TEX" ] && return; while IFS='=' read -r p f; do q="$O/TGA/$p"; if [ -e "$B/tex/$p" ]; then cp -p "$B/tex/$p" "$q"; else rm -f "$q"; fi; done < $B/tex.txt; echo "textures put back"; }
texin
for a in "$@"; do c=${a%%=*}; s=${a#*=}; NAMES="$NAMES $c"; if [ -e $O/$c.wld ]; then cp -p $O/$c.wld $O/$c.aid $B/; else NEW="$NEW $c"; fi; cp $s.wld $O/$c.wld; cp $s.aid $O/$c.aid; touch $O/$c.wld $O/$c.aid; done
back() { for c in $NAMES; do if [ -e $B/$c.wld ]; then cp -p $B/$c.wld $B/$c.aid $O/; else rm -f $O/$c.wld $O/$c.aid; fi; done; }
P=$(py -I $TOOLS/pasm_pending.py "$LIVE" $O 2>&1); echo "$P" | grep "^  \."; NP=$(echo "$P" | grep "^  \.wld" | grep -o "not in master [0-9]*\|different [a-z]* [0-9]*" | grep -o "[0-9]*$" | awk '{s+=$1} END {print s+0}')
[ "$NP" = "$#" ] || { echo "pending worlds $NP, asked $#: stop"; back; texback; rm -f $I/busy; exit 1; }
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w1/pasmw1.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w1' -PassThru).Id" | tr -d '\r'); echo "pid $PID $(date +%T)"; sleep 10
bld() { L=$S/build_lc$T$1.log; powershell -NoProfile -ExecutionPolicy Bypass -STA -File "$(cygpath -w $TOOLS/inst/wbuild.ps1)" -Instance 1 $2 -TimeoutMinutes 240 > $L 2>&1; echo "[$(date +%T)] $1: $(grep "pasm done\|worlds baked\|errors\|report" $L | tr '\r\n' '  ')"; grep -q "pasm done" $L && tasklist | grep -qi "^pasmw1"; }
fail() { echo "NOT DONE at $1: left as it is, busy kept, pid $PID"; echo BAKE_FAILED; exit 1; }
stale() { bad=0; for c in $NAMES; do s=$(py -I ../w2g/work/lmstale.py "$LIVE" $O $c 2>&1 | tail -n1); echo "  lmstale $c: $s"; echo "$s" | grep -q "old or missing 0 " && ! echo "$s" | grep -q "current 0 " || bad=1; done; }
bld a -EmptyBakeFolders || fail a
stale; V=""; for c in $NAMES; do case "$VIS2" in *" $c "*) V="$V $c";; esac; done
if [ -n "$V" ]; then for c in $V; do touch $O/$c.wld $O/$c.aid; done; echo "second compile:$V"; bld b "" || fail b; fi
stale; for k in c d; do [ $bad = 0 ] && break; bld $k "" || fail $k; stale; done; [ $bad = 0 ] && echo "LMSTALE OK" || echo "LMSTALE NOT CLEAN"
cp -p "$LIVE" snaps/$T.tmp && mv snaps/$T.tmp snaps/$T.mst
powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { 'did not close' } }"
cp -p $CLEAN "$LIVE" && cmp "$LIVE" $CLEAN && back && texback && rm -f $I/busy && echo "put back"; echo "BAKE_DONE $(date +%T)"
