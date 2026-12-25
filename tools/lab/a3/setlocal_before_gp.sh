# setlocal.sh <APE folder> [tga folder] : worker 2's Local emptied and filled with that APE folder (+ TGA), no master
set -u; W=/d/unpasm-source/Instances/w3; P=$W/PasmFolders
tasklist | grep -i "^pasmw3" && { echo "pasmw3 running"; exit 1; }
[ -d $P/Local_before_mesh ] || { echo "Local not moved aside"; exit 1; }
rm -rf $P/Local; mkdir -p $P/Local/LightMaps $P/Local/VIS; cp -rp "$1" $P/Local/APE; [ $# -gt 1 ] && cp -rp "$2" $P/Local/TGA; rm -f $P/xboxmst/mettlearms_xb.mst; ls $P/Local
