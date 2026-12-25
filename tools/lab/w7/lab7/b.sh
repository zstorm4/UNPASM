#!/bin/bash
# b.sh <new work folder>: builds the fitter, lab.exe, from this repository: a copy of src with src.patch, compiled with the files here.
# Needs Git Bash (patch) and the .NET Framework's csc.exe. It writes in the work folder only and deletes nothing: one that already has a src is refused.
# Author: Claude
set -e
[ -n "$1" ] || { echo "b.sh <new work folder>"; exit 1; }
H=$(cd "$(dirname "$0")" && pwd); S=$(cd "$H/../../../../src" && pwd); mkdir -p "$1"; O=$(cd "$1" && pwd)
[ -e "$O/src" ] && { echo "$O already has a src: choose a new folder"; exit 1; }
mkdir -p "$O/src/lab"; cp -r "$S/core" "$S/lmtools" "$O/src/"
(cd "$O" && patch -p1 --binary -s < "$H/src.patch")
P="$O/src/lmtools/Program.cs"; grep -q "static int Main( string\[\] asArgs )" "$P"; sed -i 's/static int Main( string\[\] asArgs )/internal static int MainOld( string[] asArgs )/' "$P"		# (the lab has its own Main and hands lmtools' commands on)
cp "$H"/*.cs "$O/src/lab/"; cd "$O"
{ echo '/nologo /optimize+ /unsafe /platform:x64 /target:exe /nowarn:0675,0162,0168,0219,0649,0169,0414 /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /define:LMTOOLS /main:Unpasm.Lab /out:lab.exe'; for d in core lmtools lab; do echo "src\\$d\\*.cs"; done; } > lab.rsp
MSYS2_ARG_CONV_EXCL='*' "$(cygpath "$WINDIR")/Microsoft.NET/Framework64/v4.0.30319/csc.exe" @lab.rsp && echo "built $O/lab.exe"
