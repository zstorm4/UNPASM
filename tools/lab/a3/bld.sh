# bld.sh <bNN>: build the branch into a3\bNN with the tables
cd /d/unpasm-source/Output/meshwork/a3; powershell -ExecutionPolicy Bypass -File src/src/build.ps1 -OutDir "D:\\unpasm-source\\Output\\meshwork\\a3\\$1" 2>&1 | grep -iE "error|built" | cut -c1-200; for f in standins pasmlayout blenderlayout lmpass lmtexel; do cp -p ../bm43/$f.csv $1/; done
