# bm.sh <out>: srcm built
cd /d/unpasm-source/Output/meshwork/w4n; mkdir -p $1; cp -rn y1/* $1/; powershell -NoProfile -ExecutionPolicy Bypass -File srcm/src/build.ps1 -OutDir "$(cygpath -w $PWD)\\$1" 2>&1 | grep -i "error\|built" | cut -c1-300
