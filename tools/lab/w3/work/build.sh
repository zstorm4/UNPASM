cd /d/unpasm-source/Output/meshwork/w3m && powershell -NoProfile -ExecutionPolicy Bypass -File src/src/build.ps1 -OutDir "$(cygpath -w $PWD/$1)" && cp ../bm53/*.csv $1/ && ls $1
