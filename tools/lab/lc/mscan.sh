# mscan.sh <world> : each texture on a see-through shader (solid ones too), its pass moved by -9..+9 of 255 (the DXT3 step), over the whole world: blocks that come to retail's / leave it -> tmp/ms_<world>.txt
w=$1; cd /d/unpasm-source/Output/meshwork/LC; S=$w/ctl/sim; A=$(tr -d '\r\n' < $S/amb.txt); ./rt.exe $S/kx.csv ret/$w $A -list 99999 > tmp/b_$w.txt; MSOLO=msolo.csv bash sim1m.sh $S walkx.csv ms.csv d.txt objp2.csv
echo "== $w: $(tail -1 tmp/b_$w.txt)"; cut -d, -f4 $S/msolo.csv | sort | uniq -c | awk '{printf "%s:%s ",$2,$1}' | cut -c1-1500; echo; ./rt.exe $S/kx.csv ret/$w $A -masks $S/msolo.csv | grep "^solo" > tmp/ms_$w.txt; rm -f $S/msolo.csv.tmp
py mrange.py $w
