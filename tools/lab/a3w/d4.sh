cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=/d/unpasm-source/Output/lmplace/src
./b24/lmtools.exe wldkinds $R $S -out d4 > work/d4.out 2>&1; cp -p $S/*.aid d4/
./b24/lmtools.exe wldkinds $R d4 -forecast > work/fc_d4.txt 2>&1
for f in d4/*.wld; do w=$(basename $f .wld); echo "$w|$(./b24/lmtools.exe lmpack $f -check $R $w 2>&1 | grep 'all vol' | sed 's/all volumes: //;s/ triangles.*//')"; done > work/lp_d4.txt
join -t'|' <(sort work/lp.txt) <(sort work/lp_d4.txt) | awk -F'|' '{split($2,a," ");split($4,b," ");t+=b[1]-a[1];if(a[1]!=b[1])print $1,$2,"->",$4}END{print "sum of changes",t}'
grep -o "in [0-9]* of [0-9]* volumes" work/fc_d4.txt | awk '{a+=$2;b+=$4}END{print "volumes",a,b}'; grep -o "[0-9]* of [0-9]* automatic" work/fc_d4.txt | awk '{a+=$1;b+=$3}END{print "ids",a,b}'; grep -c "no one order" work/d4.out; echo FINISHED
