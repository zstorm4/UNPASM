C=/d/unpasm-source/Work5/t3/cs; export NCPU=2 CPU0=${CPU0:-8}
run() { DUMPRAW=raw_$1.csv $C/sim10b.exe walk.csv w.lmv lights.txt $2 $C/Hemisphere.h z$1 -1e5 -1e5 -1e5 1e5 1e5 1e5 -lights $3 -amb 0,0,0 -bounce 500 -free lmfit010 -iters 0 -objtris objx.csv -masks mg.csv > z$1.log 2>&1; rm -f z$1_tex.csv; echo "$1 $(date +%T)"; }
run h h.aid dnone.txt; run z z.aid dnone.txt; NOSKY=1 run ns src.aid d.txt; echo RAWDONE
