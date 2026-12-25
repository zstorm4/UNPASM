#!/bin/bash
# diag2.sh: as diag.sh on agent 2's build b141 (main f39b5be + WideSearch, read only): the first search's last order (invlast) and
# what WideSearch does with each list alone; 1 job, one mesh at a time; "stop2" file ends it after the mesh running
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
mkdir -p w
while read m c; do
	[ -z "$m" ] && continue
	[ -f stop2 ] && break
	echo "$m $c start $(date +%H:%M:%S)" >> w/time.txt
	E=""; [ $m = grmrrata_00 ] && E="UNPASM_INVSTARTFILE=rrata599_pl.txt"
	env $E UNPASM_ONLYCLUSTER=$c UNPASM_INVDIAG=1 UNPASM_INVLAST=1 UNPASM_LISTDUMP=1 ../a2/b141/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst w/x_$m --flat --jobs 1 $m > w/$m.out 2>&1
	echo "$m exit $? $(date +%H:%M:%S)" >> w/time.txt
done <<'L'
gomkskiff00 0,1017
gocc_sky02 0
grmrrata_00 599
grdhshady00 4394
grmttitan00 7209
grd3amb3_00 0
godm_sbri00 495
gomp04hil2b 384
grdggltchmp 795,4491,5317,5764,6405
grdrrata_00 60
grmppreda00 0,1360,7214
goshstarfld 0
gf_emp02 0
gowr_sky 0
gocc_tank04 150
gomkskiff02 0,1160
godt_statue 312,1864
grmctank_00 378,1669
gowj_cage_2 0
gowr_rat 0
gowt_rat 0,1368
godm_dead03 0
gocf_glegs 1226
grmmmortrd0 0
grdrratad01 0,1895
grmrratad00 0,1895
grdislim_01 347
grzzboss_00 5352
grmggrunt00 7240
grzazomba00 6615
grmmmortr00 597
L
echo done >> w/time.txt
