#!/bin/bash
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
./pq.sh p5 skfK gomkskiff00 0,1017 > p/fin.log 2>&1
./pq.sh p5 skfN gomkskiff00 0,1017 UNPASM_KEEPFACES=0 >> p/fin.log 2>&1
./pq.sh p5 holog gowr_holog 0 UNPASM_WIDEMAXFACES=3000 >> p/fin.log 2>&1
echo done >> p/fin.log
