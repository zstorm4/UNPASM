# mw2.sh <world>... : mw.sh's scan again with LC/Local's alphas as they are now (applyalpha.py); inputs kept; results in tmp2
cd /d/unpasm-source/Output/meshwork/LC; X=tmp2
for w in "$@"; do S=$w/ctl/sim; echo "$(date +%T) $w"; { A=$(tr -d '\r\n' < $S/amb.txt); py mgen.py $S; py objlist.py $w/ctl/$w.wld $S/objx.csv $S/objp2.csv
 MSOLO=msolo.csv bash sim1m.sh $S walkx.csv k2.csv d.txt objp2.csv; ./rt.exe $S/k2.csv ret/$w $A -list 99999 > $X/b_$w.txt; echo "textures: $(cut -d, -f4 $S/msolo.csv | sort | uniq -c | awk '{printf "%s:%s ",$2,$1}')"
 LIVEBAD=tmp/lb_$w.txt ./rt.exe $S/k2.csv ret/$w $A -masks $S/msolo.csv | grep "^solo" > $X/ms_$w.txt; rm -f $S/msolo.csv.tmp; } > $X/m_$w.txt 2>&1
 echo "== $w live $(wc -w < tmp/lb_$w.txt) sim before $(tail -1 tmp/b_$w.txt | grep -o "sim [0-9]*,") now $(tail -1 $X/b_$w.txt | grep -o "sim [0-9]*,") left of live's $(py left.py $w)"; done
