# swap24.sh : once o24 is scored: the late passes (b160) on o24's own files of the meshes left there with only spheres / averages off, the changed
# ones into p34 = o24\APE, compiled on worker 3 (set it up first: busy, Local -> Local_before_mesh) against norm_r24.tsv
cd /d/unpasm-source/Output/meshwork/a3; cp ../norm_r24.tsv norm_o24.tsv
awk -F'\t' '{k=$2; gsub(/(bone sphere|segment sphere|mtl avgpos):[0-9]+ ?/,"",k); if(k ~ /^ *$/) print $1}' ../fine_r24.tsv | grep -v gf_shield02 > left24.txt; wc -l < left24.txt
sed 's#meshwork/o23/APE#meshwork/o24/APE#' crun.sh > crun24.sh; JOBS=${JOBS:-3} bash crun24.sh s24 b160 "" $(cat left24.txt)
cp -rp ../o24/APE p34; for m in $(ls s24/APE | grep ape$); do cmp -s s24/APE/$m p34/$m || { cp -p s24/APE/$m p34/$m; echo "changed $m"; }; done
bash round2.sh r34 /d/unpasm-source/Output/meshwork/a3/p34 o24
