cd /d/unpasm-source/Output/meshwork/a3; W=D:/unpasm-source/Output/meshwork/a3
for i in $(seq $1 $2); do j=$((i+1)); CIN=rk$i COUT=rkr$i py -I z_cons.py || exit 1
UNPASM_CHAINREF=$W/rkr$i UNPASM_CHAINTO=1 UNPASM_CHAINONLY=1 UNPASM_RESUMEAPE=$W/rk$i b227/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst rkx --flat --jobs 1 --chainnets 2 "gowr_rock a" gowr_rockb gowr_rockc gowr_rockd 2>&1 | grep "chainto" | cut -c12-80 | tr '\n' ';'; echo; mkdir -p rk$j; cp rkx/APE/gowr_rock[a\ bcd]*.ape rk$j/; rm -f rk$j/gowr_rock.ape; done
