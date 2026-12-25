# score.sh <snapshot> <tag> <world>=<copy> ... : four measures + instkinds, lmsettings, worldinfo + bytes, for each copy.  Reads the snapshot only.
cd /d/unpasm-source/Output/meshwork/a3w; B=$1; T=$2; shift 2; R=/d/unpasm-source/Original_Sources/retailxbox.mst; U=./b42/lmtools.exe; G=../../..; mkdir -p sc/$T
for a in "$@"; do w=${a%%=*}; c=${a#*=}; D=sc/$T/$c; mkdir -p $D; echo "=== $w = $c"
 $U lmcompare $R $B $w=$c -export $D/lmv > $D/lmc.txt 2>&1; grep -o 'fine[^;]*\|RMS[^;]*' $D/lmc.txt | head -6
 $U lmmap $R $B $D/map $w=$c -px 300 2>&1 | grep -o 'rms [0-9./]*' | head -1 | sed 's/^/all texels /'
 /d/unpasm-source/Code/unpasm/unpasm_vr.exe vrdiff $R $B $D/vr.txt $w=$c -dump $D/vd.csv > /dev/null 2>&1; py -I /d/unpasm-source/Output/inv/st1r/objsum.py $D/vr.txt
 for k in instkinds lmsettings worldinfo; do $U $k $R $w > $D/${k}_r.txt 2>&1; $U $k $B $c > $D/${k}_c.txt 2>&1; diff <(sed "s/$w/W/g" $D/${k}_r.txt) <(sed "s/$c/W/g" $D/${k}_c.txt) > $D/$k.diff && echo "$k as retail's" || echo "$k differs: $(wc -l < $D/$k.diff) lines"; done
 mkdir -p sc/$T/raw_$c; done
[ -d sc/$T/all ] || $U raw "$B" sc/$T/all wld > /dev/null 2>&1
for a in "$@"; do w=${a%%=*}; c=${a#*=}; cp sc/$T/all/$c.wld sc/$T/raw_$c/$w.wld; py -I ../wld/wsplit.py sc/$T/raw_$c sc/$T/raw_$c/vol > /dev/null; echo "$c: $(py -I work/vlit.py work/ret sc/$T/raw_$c/vol $w)"; (cd ../wld; WMASKED_LMTOOLS=../a3w/b30/lmtools.exe py -I wmasked.py ../a3w/sc/$T/raw_$c $w 2>&1 | tail -60 | cut -c1-300); done
