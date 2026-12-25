# mw.sh <world>... : for each: exact simulator inputs of the deployed source (kept if made), one run (base texels + what each see-through texture stops), and the scan over their lost alpha -> tmp/m_<world>.txt
cd /d/unpasm-source/Output/meshwork/LC; O=/d/unpasm-source/Original_Sources/PASM/PasmFolders/Local
for w in "$@"; do S=$w/ctl/sim; echo "$(date +%T) $w"; { mkdir -p $w/ctl $w/cut
 if [ ! -s $S/walkx.csv ] || [ ! -s $S/objx.csv ]; then cp $O/$w.wld $O/$w.aid $w/ctl/
 UNPASM_LOCAL=- /d/unpasm-source/Code/unpasm/lmtools.exe walklists 'D:\unpasm-source\Original_Sources\retailxbox.mst' $(cygpath -w $PWD/$w/ctl) $(cygpath -w $PWD/$w/cut) $w -wld > $w/cut.log 2>&1
 bash prepw.sh $PWD/$w/ctl $w > $w/prep.log 2>&1; py walkcut.py $w/cut/$w.wld $w/ctl/$w.wld $S/walkx.csv; py retpages.py $w; fi
 py -I amb.py $S/lights.txt > $S/amb.txt; A=$(tr -d '\r\n' < $S/amb.txt); py objlist.py $w/ctl/$w.wld $S/objx.csv $S/objp2.csv; py livebad.py $w
 MSOLO=msolo.csv bash sim1m.sh $S walkx.csv kx.csv d.txt objp2.csv; grep "kDOP\|xcep\|matched" $S/kx.csv.log | sort -u; ./rt.exe $S/kx.csv ret/$w $A -list 99999 > tmp/b_$w.txt; cut -c1-200 tmp/b_$w.txt; echo "textures: $(cut -d, -f4 $S/msolo.csv | sort | uniq -c | awk '{printf "%s:%s ",$2,$1}')"
 LIVEBAD=tmp/lb_$w.txt ./rt.exe $S/kx.csv ret/$w $A -masks $S/msolo.csv | grep "^solo" > tmp/ms_$w.txt; rm -f $S/msolo.csv.tmp $S/z_*.csv $S/ks.csv $S/so.csv $S/ms.csv $S/kz.csv; } > tmp/m_$w.txt 2>&1
 echo "== $w $(grep "live blocks" tmp/m_$w.txt | grep -o "unlike.*") live; $(tail -1 tmp/b_$w.txt | grep -o "sim [0-9]*,") "; py mrange.py $w | grep -v "NO EFFECT"; done
