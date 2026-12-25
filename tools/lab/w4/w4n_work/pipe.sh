# pipe.sh <world> <siblings> : labels, objects' order from retail's lists, link facts (walkjoin) over every kind -> l1; each kind from the best of l1, o1, wh_t -> p1
cd /d/unpasm-source/Output/meshwork/w4n; w=$1; R=../../../Original_Sources/retailxbox.mst; mkdir -p o1
[ -s lb/$w.txt ] || py -I py/label.py wh_t/$w.wld "$2" lb/$w.txt 2>&1 | tail -1 | cut -c1-200
./b2/lmtools.exe lmjoint $R d7 $w -objs lb/$w.txt par2/$w.tsv lb/$w.lists; py -I py/objord.py lb/$w.lists lb/$w.order | head -2 | cut -c1-300
py -I py/byobj.py wh_t/$w.wld lb/$w.txt lb/$w.order o1/$w.wld; echo "o1: $(bash work/chk2.sh o1 $w | grep "lists:\|all vol\|averages" | cut -c1-100 | tr '\n' '|')"
J=1 py -I py3/links.py $w o1 - l1 '*' > x/l1_$w.out 2>&1; echo "l1: $(bash work/chk2.sh l1 $w | grep "lists:\|all vol\|averages" | sed 's/  off .*;//' | cut -c1-100 | tr '\n' '|')"
bash work/chk2.sh wh_t $w > /dev/null; py -I py/pick.py $w p1 l1 o1 wh_t | cut -c1-900; bash work/chk2.sh p1 $w | cut -c1-900
