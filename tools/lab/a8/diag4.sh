#!/bin/bash
# diag4.sh: as diag3.sh (a8\b4, WideSweep on, the short moves), into s\, the lists without collision data first; the short moves
# held to 4000 runs a pass; "stop4" file ends it after the mesh running
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
while read m c; do
	[ -z "$m" ] && continue
	[ -f stop4 ] && break
	echo "$m $c start $(date +%H:%M:%S)" >> s/time.txt
	env UNPASM_WIDESWEEP=1 UNPASM_SHORTCLIMB=3 UNPASM_SHORTPAIRNEAR=4 UNPASM_SHORTCLIMBRUNS=4000 UNPASM_ONLYCLUSTER=$c UNPASM_INVDIAG=1 UNPASM_INVLAST=1 UNPASM_LISTDUMP=1 ./b4/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst s/x_$m --flat --jobs 1 $m > s/$m.out 2>&1
	echo "$m exit $? $(date +%H:%M:%S)" >> s/time.txt
done <<'L'
grmppreda00 7214
grmctank_00 1669
gowr_sky 0
grdrratad01 1895
grdislim_00 347
grzazomba00 6615
gomkskiff02 0
gocc_tank04 150
grdzzobby00 0
godt_statue 312
grdrrata_00 60
goshstarfld 0
L
echo done >> s/time.txt
