# bakeset.sh <tag> <item>... : lcbake, then pasm's TGAs kept (keep/<tag>), and byte differences of each item (first item under the world's own name)
T=$1; shift; cd /d/unpasm-source/Output/meshwork/LC; bash lcbake.sh $T "$@" > bake_$T.out 2>&1; grep -v "^  \.\|not in master" bake_$T.out | cut -c1-200
grep -q BAKE_DONE bake_$T.out || exit 1; mkdir -p keep/$T; cp -rp /d/unpasm-source/Instances/w1/PasmFolders/Local/LightMaps/* keep/$T/
