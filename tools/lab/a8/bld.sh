#!/bin/bash
# bld.sh <build>: a8\src built into a8\<build>, the tables copied from b4
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
powershell -ExecutionPolicy Bypass -File src/src/build.ps1 -OutDir "$(cygpath -w "$PWD/$1")" 2>&1 | tail -3
cp -p b4/*.csv $1/ 2>/dev/null
ls -la $1/lmtools.exe
