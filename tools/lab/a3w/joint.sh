# joint.sh <out dir> <-direct or ""> <world>...
cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst; S=gate58/src2; O=$1; D=$2; shift 2; mkdir -p $O
for w in "$@"; do cp -p $S/$w.aid $O/; echo "== $w $(date +%T)"; ./b48/lmtools.exe wldkinds $R rec/gm $w $D -search 500 -v -out $O 2>&1 | grep "triangles: \|answer\|stripped" > work/joint_$w.log
	grep stripped work/joint_$w.log; echo "  charts $(grep "^$w" work/lp_gate58_src.txt) -> $(./b48/lmtools.exe lmpack $O/$w.wld -check $R $w | grep "all vol")"; ./b48/lmtools.exe wldkinds $R $O $w -strips work/stj_$w.tsv; done; echo JOINT_END
