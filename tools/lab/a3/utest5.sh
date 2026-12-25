# utest.sh <build> <out> <meshes...>: UseOrder asked of every list, the orders themselves from s145
cd /d/unpasm-source/Output/meshwork/a3; B=$1; O=$2; shift 2
UNPASM_USEORDERTEST=1 UNPASM_RESUMEAPE='D:/unpasm-source/Output/meshwork/a3/r45ape' $B/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst tu --flat --jobs 1 --nocomboorder "$@" > $O 2>&1
grep "useorder:" $O | awk '{k=($0~/FOUND/)?($0~/but for/?"found but sum":"found"):"left"; n[k]++} END{for(k in n)print k,n[k]}'
