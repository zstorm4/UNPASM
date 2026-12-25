# score.sh <snapshot> <tag> <world[=copy]>... : W2's score.sh writing only under LC: four measures, instkinds, lmsettings, worldinfo, wmasked. Reads the snapshot only.
cd /d/unpasm-source/Output/meshwork/LC; B=$1; T=$2; shift 2; R=/d/unpasm-source/Original_Sources/retailxbox.mst; U=../bm53/lmtools.exe; mkdir -p sc/$T
[ -d sc/$T/all ] || $U raw "$B" sc/$T/all wld > /dev/null 2>&1
for a in "$@"; do w=${a%%=*}; c=${a#*=}; D=sc/$T/$c; mkdir -p $D; O=$D/score.txt; { echo "=== $c = $w"
 $U lmcompare $R $B $w=$c -export $D/lmv > $D/lmc.txt 2>&1
 $U lmmap $R $B $D/map $w=$c -px 300 2>&1 | grep -o 'rms [0-9./]*' | head -1 | sed 's/^/all texels /'
 /d/unpasm-source/Code/unpasm/unpasm_vr.exe vrdiff $R $B $D/vr.txt $w=$c -dump $D/vd.csv > /dev/null 2>&1; py -I /d/unpasm-source/Output/inv/st1r/objsum.py $D/vr.txt
 $U instkinds $R $B $a > $D/instkinds.txt 2>&1; tail -3 $D/instkinds.txt | cut -c1-300
 for k in lmsettings worldinfo; do [ -s sc/ret_${w}_$k.txt ] || $U $k $R $w > sc/ret_${w}_$k.txt 2>&1; $U $k $B $c 2>&1 | sed "s/$c/$w/g" > $D/${k}_c.txt; diff --strip-trailing-cr sc/ret_${w}_$k.txt $D/${k}_c.txt > $D/$k.diff && echo "$k as retail's" || echo "$k differs: $(wc -l < $D/$k.diff) lines"; done
 rm -rf $D/map; X=$D/r; mkdir -p $X; cp sc/$T/all/$c.wld $X/$w.wld; py -I ../wld/wsplit.py $X $X/vol > /dev/null; py -I ../a3w/work/vlit.py ../a3w/work/ret $X/vol $w; rm -rf $X/vol
 G=wm_${T}_$c; rm -rf wm/vol_$G wm/sec_$G.tsv $D/$G; mv $X $D/$G; (cd wm; py -I wmasked.py ../$D/$G $w 2>&1 | cut -c1-400); rm -rf wm/vol_$G wm/sec_$G.tsv; } > $O 2>&1
done
