# rawcmp.sh <tag> : m_<tag>.mst's meshes against retail's, byte for byte; writes cmp_<tag>.txt (SAME/DIFF/MISSING name)
cd /d/unpasm-source/Output/meshwork/a2c; T=$1; rm -rf raw_$T; mkdir raw_$T; ../b0/lmtools.exe raw m_$T.mst raw_$T ape | tail -1
for f in ../ret_raw/*.ape; do n=$(basename "$f" .ape); if [ ! -f "raw_$T/$n.ape" ]; then echo "MISSING $n"; elif cmp -s "$f" "raw_$T/$n.ape"; then echo "SAME $n"; else echo "DIFF $n"; fi; done > cmp_$T.txt
cut -d' ' -f1 cmp_$T.txt | sort | uniq -c
