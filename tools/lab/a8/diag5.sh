#!/bin/bash
# diag5.sh: as diag.sh (bm28, the class only) for the lists not yet dumped; into d\; "stop5" ends it after the mesh running
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
while read m c; do
	[ -z "$m" ] && continue
	[ -f stop5 ] && break
	echo "$m $c start $(date +%H:%M:%S)" >> d/time.txt
	UNPASM_ONLYCLUSTER=$c UNPASM_INVDIAG=1 UNPASM_INVLAST=1 UNPASM_LISTDUMP=1 ../bm28/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst d/x_$m --flat --jobs 1 $m > d/$m.out 2>&1
	echo "$m exit $? $(date +%H:%M:%S)" >> d/time.txt
done <<'L'
grdggltchmp 6405
godt_statue 312,1864
gomp04hil2b 690
grmppreda00 1360
goshstarfld 0
grdzzobby00 638,1783
gomkskiff02 0,1160
grdrrata_00 60
gf_emp02 0
gocc_tank04 150
gowj_cage_2 0
gowr_rat 0
gowt_rat 0,1368
godm_dead03 0
gocf_glegs 1226
L
echo done >> d/time.txt
