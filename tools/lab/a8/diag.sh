#!/bin/bash
# diag.sh: INVLAST dump (a1\t10\cls.sh's form) of o23's left lists a1's t10 does not hold; main's build bm28, 1 job, one mesh at a time
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
while read m c; do
	[ -z "$m" ] && continue
	[ -f stop ] && break
	echo "$m $c start $(date +%H:%M:%S)" >> d/time.txt
	UNPASM_ONLYCLUSTER=$c UNPASM_INVDIAG=1 UNPASM_INVLAST=1 UNPASM_LISTDUMP=1 ../bm28/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst d/x_$m --flat --jobs 1 $m > d/$m.out 2>&1
	echo "$m exit $? $(date +%H:%M:%S)" >> d/time.txt
done <<'L'
grmrrata_00 599
grdzzobby00 0,638,1783
grdhshady00 4394
grmttitan00 7209
grd3amb3_00 0
godm_sbri00 495
gomp04hil2b 384
grdrrata_00 60
grmppreda00 1360,7214
goshstarfld 0
gf_emp02 0
gowr_sky 0
gocc_tank04 150
gomkskiff02 0,1160
godt_statue 312,1864
grmctank_00 1669
gowj_cage_2 0
gowr_rat 0
gowt_rat 0,1368
godm_dead03 0
gocf_glegs 1226
grmmmortr00 597
L
echo done >> d/time.txt
