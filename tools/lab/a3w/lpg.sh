cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst
for d in rec/gb gate58/src; do o=work/lp_$(echo $d | tr / _).txt; for f in $d/*.wld; do w=$(basename $f .wld); echo "$w|$(./b42/lmtools.exe lmpack $f -check $R $w 2>&1 | grep 'all vol' | sed 's/all volumes: //;s/ triangles.*//')"; done > $o; done
join -t'|' <(sort work/lp_rec_gb.txt) <(sort work/lp_gate58_src.txt) | awk -F'|' '$2==$3{n++} $2!=$3{print $1,$2,"->",$3} END{print n,"the same"}'
