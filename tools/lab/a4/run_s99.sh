#!/bin/bash
# s99: c62 (mesh-a4 634b480 on main 024167d) on set70.txt, then s100: the right sample sample23.txt, 2 jobs (1 kept for the seg 20 work)...
# (the names go on the command line: lmtools meshes takes no UNPASM_ONLY)
cd /d/unpasm-source/Output/meshwork/a4 || exit 1
for p in "s99 set70.txt" "s100 sample23.txt"; do set -- $p
	echo "$1 start $(date +%H:%M:%S)" >> s99.time
	UNPASM_SEGDIAG=1 ./c62/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst $1 --flat --jobs 2 $(tr -d '\r' < $2 | tr '\n' ' ') > $1.out 2>&1
	echo "$1 exit $? $(date +%H:%M:%S)" >> s99.time
done
