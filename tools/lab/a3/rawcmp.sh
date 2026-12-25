# rawcmp.sh <tag> : m_<tag>.mst's meshes against retail's, byte for byte; writes cmp_<tag>.txt (SAME/DIFF/MISSING name)
cd /d/unpasm-source/Output/meshwork/a3; T=$1; rm -rf raw_$T; mkdir raw_$T; ../b0/lmtools.exe raw m_$T.mst raw_$T ape | tail -1
py -I py/rawcmp.py $T
