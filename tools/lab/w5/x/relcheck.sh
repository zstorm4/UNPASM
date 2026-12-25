# relcheck.sh <data folder> [<tag>] : main's rule of 12/24: the RELEASED unpasm (origin/main, build w1\rel) on a new set of data files must write the same worlds as on the deployed ones
# (it skips the lines it does not know). Compares every .wld and .aid. Baseline rel_base = the deployed files (Code\unpasm\Recovered), made again when one of them changed.
cd /d/unpasm-source/Output/meshwork/w1; DEP=/d/unpasm-source/Code/unpasm/Recovered; T=${2:-$(echo $1 | tr '/\\: ' '____')}; mkdir -p relc
mk() { rm -rf relc/d_$2 relc/$2; mkdir -p relc/d_$2; cp -r "relsrc/src/Recovered Data/." relc/d_$2/; mkdir -p relc/d_$2/Worlds; cp -r /d/unpasm-source/GitHub/Metal-Arms-Light-Map-Recovery-Data-Files/Tables relc/d_$2/; cp $DEP/*.txt relc/d_$2/Worlds/; [ -n "$1" ] && cp $1/*.txt relc/d_$2/Worlds/
 ./rel/unpasm.exe 'D:\unpasm-source\Original_Sources\retailxbox.mst' "$(cygpath -w $PWD/relc/$2)" --steps worlds --data "$(cygpath -w $PWD/relc/d_$2)" --yes --offline > relc/$2.out 2>&1; }
H=$(cat $DEP/*.txt | md5sum | cut -c1-32); [ "$(cat relc/base.md5 2>/dev/null)" = "$H" ] || { mk "" base; echo $H > relc/base.md5; }
[ -s relc/base/we01multi01.wld ] || find relc/base -name we01multi01.wld | grep -q . || { rm -f relc/base.md5; echo 'baseline failed'; tail -3 relc/base.out; exit 1; }
mk "$1" $T; n=0; k=0; for f in $(cd relc/base; find . -name '*.wld' -o -name '*.aid' | sort); do k=$((k+1)); cmp -s relc/base/$f relc/$T/$f && n=$((n+1)) || echo "RELEASE CHANGES $f"; done; echo "$T: release writes the same $n of $k files"
