cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=/d/unpasm-source/Output/lmplace/src; mkdir -p d10 d11
for w in $(awk -F'\t' '$1!~/multi/ && $9==0 && $5>=12 && $7!=1 && $10!=0{print $1}' work/st_d9.tsv | uniq); do
	cp -p $S/$w.aid d10/; cp -p $S/$w.aid d11/
	echo "== $w $(date +%T)"; ./b43/lmtools.exe wldkinds $R $S $w -direct -search 1000 -v -out d10 2>&1 | grep "found\|left\|stripped"
	a=$(./b43/lmtools.exe lmpack d9/$w.wld -check $R $w); b=$(./b43/lmtools.exe lmpack d10/$w.wld -check $R $w)
	echo "charts $(echo "$a" | grep "all vol") => $(echo "$b" | grep "all vol")"
	no=$(diff <(echo "$a" | sed -n 's/^vol \([0-9]*\):.*, \([0-9]*\) at the same.*/\1 \2/p') <(echo "$b" | sed -n 's/^vol \([0-9]*\):.*, \([0-9]*\) at the same.*/\1 \2/p') | awk '$1=="<"{o[$2]=$3} $1==">"&&$3<o[$2]{print $2+0}' | paste -sd,)
	if [ -n "$no" ]; then echo "again without volumes $no"; ./b43/lmtools.exe wldkinds $R $S $w -direct -search 1000 -novols $no -out d11 2>&1 | grep stripped; else cp -p d10/$w.wld d11/; fi
	echo "after $(./b43/lmtools.exe lmpack d11/$w.wld -check $R $w | grep "all vol")"; ./b43/lmtools.exe wldkinds $R d11 $w -strips work/st11_$w.tsv
done; echo SEARCHED
