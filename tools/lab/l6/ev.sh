# ev.sh <file>... : unlike blocks / texels / vertices of lamp files w/<file>.txt
cd /d/unpasm-source/Output/meshwork/L6; export KEPT=sky/dyn.txt L6CULL=0.002; for v in "$@"; do UV=2 L6GN='^mw1:x' UMIN=0.00001 L6OUT=w/zz.txt bash l6u.sh ux w/$v.txt w/ev_$v.log; echo "$v $(grep 'ux start' w/ev_$v.log | sed 's/ux start//')"; done
