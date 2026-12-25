#!/bin/bash
# o27: full mesh extraction (the user 12/23: "do a full run normally, without the incremental mode"), build bm52 =
# meshwork\src a467a18 (all of 12/23's merged mesh code: WideSearch, PrimOrder, SegMtlLodMajor, CopySeat / PacketSeat,
# ForceClimb, FirstUseClimb, mesh-a8s, SumChain / Sisters with its counted limit, agent 2's rratad fix). No orders, no
# resume, no list cache: every mesh searched for real. --slowfirst only sets the order meshes start in (the four rratads,
# then the slowest of o26), not what they give. 10 jobs: the main pasm is rebaking the 58 worlds beside it.
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o27 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 UNPASM_FUDIAG=1 ./bm52/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o27 --flat --jobs 10 --slowfirst o26/times.tsv 2>&1 | tee o27.out
rc=${PIPESTATUS[0]}
echo "o27 ended $(date +%H:%M:%S), exit code $rc" | tee -a o27.out
echo "$rc" > o27.done
