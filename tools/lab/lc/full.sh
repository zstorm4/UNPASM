# full.sh <world> : exact simulator for the deployed source (cut lists and objects in pasm's order), then screens.sh. Run as: bash full.sh <world> > tmp/f_<world>.txt
w=$1; cd /d/unpasm-source/Output/meshwork/LC; O=/d/unpasm-source/Original_Sources/PASM/PasmFolders/Local; mkdir -p $w/ctl $w/cut; cp $O/$w.wld $O/$w.aid $w/ctl/; S=$w/ctl/sim
UNPASM_LOCAL=- /d/unpasm-source/Code/unpasm/lmtools.exe walklists 'D:\unpasm-source\Original_Sources\retailxbox.mst' $(cygpath -w $PWD/$w/ctl) $(cygpath -w $PWD/$w/cut) $w -wld > $w/cut.log 2>&1
bash prepw.sh $PWD/$w/ctl $w > $w/prep.log 2>&1; py walkcut.py $w/cut/$w.wld $w/ctl/$w.wld $S/walkx.csv; py objlist.py $w/ctl/$w.wld $S/objx.csv $S/objp.csv; py retpages.py $w; A=$(tr -d '\r\n' < $S/amb.txt)
bash sim1.sh $S walkx.csv kx.csv d.txt objp.csv; grep "kDOP\|xcep\|matched" $S/kx.csv.log | sort -u; ./rt.exe $S/kx.csv ret/$w $A -list 99999 > tmp/b_$w.txt; cut -c1-400 tmp/b_$w.txt; bash screens.sh $w
