# we05multi05 with the we08 solver (cloud fitter 1, agent B, Dec 25)

Work folder: /home/user/work/we05m/agentB. Nothing written anywhere else (except one apt attempt, below, which was refused
and changed nothing). No pasm run, no Wine, no bakes, no commits, no pushes. CPU checked: Intel Xeon 2.30 GHz (also after the
session restart).

## 1. Setup

- Solver: /mnt/project-files/light-fitter-cloud/we08/sim copied to `sim/`. Paths changed: the compressor is
  `sim/dxt32f` + `pasm/pasm.exe` (a copy of /home/user/pasm/bin/pasm.exe, same sha256 e238ad68...); the energy cache is
  `lc/` (was /tmp/lc); temporary page files go to `shm/` (was /dev/shm); `we08multi08` names in each.sh/addc.py/bake.cpp/
  rate.cpp/resid.cpp/mdiff.cpp changed to we05multi05; ex.py and rigset.py (we08-only, /tmp paths) dropped.
- **dxt32f (new).** The we08 `dxt32` needs a 32-bit libc (gcc-multilib); installing it was refused here, so I rebuilt the
  same tool freestanding (`sim/dxt32f.c`: raw int 0x80 syscalls, bump allocator, x87 floor, same IAT patch list, same
  options block, same TEB/fs setup). pasm's compressor never calls pow on lightmaps (checked with DXD=1). Verified: it
  compresses pasm's own uncompressed r1-c pages (r1-c/tga) to bytes **identical** to the DXT3 pages in r1-c's master, on all
  four pages. Machine-only: it runs pasm.exe code; never put it, pasm.exe or anything from the master in a repo.
- Exporter: my own lmtools copy in `lab/`: UNPASM-mesh `src/core` + `src/lmtools` copied, plus the we08 lab's SceneDump.cs
  (lmscene/lmverts/lmobj/lmshapes, 4 lines in Program.cs's switch), NetCoreInit.cs, and the patched PasmMath.cs (Linux mmap
  instead of VirtualAlloc; mesh-wip's own lmtools can't run `walklists` on Linux because of that). Built with dotnet 8.
- World: the current data file (37d10c7) built with the mesh lmtools (`worlds --recover`), `walklists -wld` with the lab
  copy, `lmscene` -> scene.bin (8279 cut + 3266 object triangles, 399,690 texels, 98 lights). Retail pages from
  retailxbox.mst (only we05's four kept, rawtga/ -> ret/). vert.csv / obj.csv from lmverts / lmobj on retail.

## 2. Verification

| | solver vs retail | solver vs pasm's own bake |
|---|---|---|
| current file (r1-c), we08 solver as shipped | 97,028 (AllBlocks) | 42 bytes in 12 blocks |
| current file, fixed solver | 97,009 (AllBlocks); **97,018 whole-page** (forecast.py) = pasm's lmbytes 97,018 | **14 bytes in 7 blocks** |
| old file (c0-a), we08 solver as shipped | 115,442 (matches pasm by luck) | 52 bytes |
| old file, fixed solver | 115,427 | 24 bytes |

Not byte-identical pages, but within 14-24 bytes of pasm's own bake on two different light sets.

**Bug found and fixed (sim/bake.h, Raster):** the edge walker accumulated its fractional coordinate in f32 (`fr = (f32)(fr + st)`).
pasm keeps it in an x87 register. On the long thin triangle 6995 (page 0045) the f32 sum crossed x = 704 one row early
(exact 703.9996), so texel 704,58 was given to triangle 6995 instead of 6996, got a wrong normal (z .077 vs .030), a 35%
wrong lamp term from lmfit050's shaftLite next to it, and after the blur a 3x3 patch 5-7 levels too bright (beside the bounce
source). Keeping both walkers' accumulators in double (RFM=3, now the default; `RFM=0` gives the old behaviour) removes it;
the initial value and the step's precision make no difference here. The old `sim/bake.h.we08orig` is kept. This may matter
on other worlds too (thin lightmap triangles); the we08 fitter's copy has the same f32 accumulator.
What is left (90 texels off by exactly 1, spread out, some copied along grown edges) looks like float-order noise.
**The energy cache must be emptied after any change to the raster** (its key hashes only scene.bin and the light).

**Placed-object scorer fix:** we05's placed objects are scaled (the gowrpipe_02 matrices), so lmobj's normals are not unit
length and the vertex model was wrong on every pipe (sum of |diff| 121,820, 1,794 of 3,733 corners equal). `sim/objn.csv` is
obj.csv with normals normalised: 9,535 and 2,428 equal. Use `VCSV=objn.csv` on we05, not obj.csv.

## 3. Findings

1. **Research 4's lamps are exact in we05.** Scaling each group of the 30 Research 4 lamps (y -59 ring, r800 pairs,
   r503 set, blue shaft lights incl. the mirrored west pair, r1055, the three WorklightSpots) by 0.9/0.95/1.05/1.1 is worse
   every time, by 1,400-30,000 bytes: x1.000 is a sharp minimum for every group. They are untouched in every candidate.
2. **The ambient floor is right** (blocks no lamp reaches: 98.1% equal; mean residual 0.00).
3. **12 fitted patch lamps hurt now** (removed one by one, greedy, solver): lmkeep028, lmfit023, 040, 078, 042, 071, 028,
   099, 030, 066, 072, 087. 097,009 -> 95,048. Several are the Research 4-seeded lamps the old fitter had moved away
   (071/072 hall1, 078 shaftLite, 066), plus little lamps that patched the old drifted copies.
4. **Jump pads = the compiled "JumpPad Light" lights, 0.4 higher, at 0.94.** All ten with the dyn light's exact colour
   (0.215686291 0.976470649 0.266666681), r80, x/z exact, y +0.4, intensity 0.94: 95,048 -> 94,605. Sharp in y (0.35 and
   0.45 worse) and in intensity (0.93, 0.95 worse); r76 i1.0 is identical to r80 i0.95 (only radius x intensity matters).
   0.94 is not one of the round strengths; maybe the colour differs slightly instead. Not chased further.
5. **The fitted fill lights converge to one height.** Refitted freely, lmfit011, 012, 019, 024, 075, 076, 077, 096, 105 all
   go to y = -134 .. -138 with near-identical colour (1, 0.97-0.98, 0.75-0.79). That looks like one designers' set of lights
   at y ~ -135 that neither Research 4 nor the old fit has. I found no fixture or placed mesh at that height (lmshapes; the
   lamp textures tewr_ligh01/02, tewrlite_01, tewrlitebak sit at y -170 to -250). Their fitted strength x radius still
   varies 145-330, so they are not one copied lamp yet. This is the best lead for the next session: fit them as a set
   (shared colour, strength and radius, common y, own x/z), then pin round values.
6. Research 4 lamps that are not in we05 (47 within its bounds): adding any one of them makes it worse or changes nothing;
   the ScaffoldLites at full strength are +50,000 bytes each.

## 4. Fitting done (all on the fixed solver)

- j1 = current - the 12 lamps (finding 3) + jump pads (finding 4): 94,605.
- e1/e2: free refit (x y z strength radius, evo, 45-60 s per light) of the big fills and their neighbours: 84,396, but the
  placed objects got worse (1,305 -> 1,368 corners off), mostly lmfit019 lighting the two east pipes.
- v1-v4: the same refits with `VCSV=objn.csv` (v4 with VW=1): 83,546 with objects better than the current file.
- g4: greedy removal again (lmfit013, 015, 016, 022, 036): 83,373.
- v5: refit of the remaining small lamps and spots (30 s each, VCSV objn): 78,637.
- v6: one more pass over every fitted light (25 s each): 78,223. A 240 s joint fit of 8 lights (40 variables) found nothing more.
- Candidates: cand1 = j1, cand2 = g4, cand3 = v6 (STATUS.md).
None of the fitted values are designers' round numbers; they are fits, exact only in the sense that the solver scores
them like pasm.

## 5. Tools I added (all in this folder)
- `lt.py` (list load/save, batch cnt), `greedy.py` (greedy removal), `jp.py` (jump-pad set), `vq.py` / `vscore.sh` /
  `vobj.py` (vertex-lit and placed-object scores), `mkcand.py` (data file from a light list: only light lines change,
  Research 4's repeated-name lines stay byte-identical, removed lights dropped), `checkonly.py`, `wldcmp.py`,
  `forecast.py` (whole-page bytes off like lmbytes, via bake + dxt32f), `mkall.sh` (candidate + all checks + build).
- `sim/dbg.cpp`, `sim/dbg2.cpp` (bounce and per-light terms at texels), `exp/` (raster experiments).
