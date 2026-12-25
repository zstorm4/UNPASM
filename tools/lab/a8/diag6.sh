#!/bin/bash
# diag6.sh (as diag4.sh, the last lists without collision data): as diag3.sh (a8\b4, WideSweep on, the short moves), into s\, the lists without collision data first; the short moves
# held to 4000 runs a pass; "stop6" file ends it after the mesh running
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
while read m c; do
	[ -z "$m" ] && continue
	[ -f stop6 ] && break
	echo "$m $c start $(date +%H:%M:%S)" >> s/time.txt
	env UNPASM_WIDESWEEP=1 UNPASM_SHORTCLIMB=3 UNPASM_SHORTPAIRNEAR=4 UNPASM_SHORTCLIMBRUNS=4000 UNPASM_ONLYCLUSTER=$c UNPASM_INVDIAG=1 UNPASM_INVLAST=1 UNPASM_LISTDUMP=1 ./b4/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst s/x_$m --flat --jobs 1 $m > s/$m.out 2>&1
	echo "$m exit $? $(date +%H:%M:%S)" >> s/time.txt
done <<'L'
grdggltchmp 6405
grmppreda00 1360
gomp04hil2b 690
L
echo done >> s/time.txt
