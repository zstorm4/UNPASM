# we05multi05: the fill lights are one designers' ring (cloud fitter 1, agent D, Dec 25)

Work folder: /home/user/work/we05m/agentD (nothing written anywhere else). No pasm run, no Wine, no bakes, no commits,
no pushes, no installs. CPU checked at the start: GenuineIntel, Intel Xeon 2.30 GHz.

## 1. Model
- Solver: /mnt/project-files/light-fitter-cloud/we08/sim (latest: double raster, exact ray distance, pasm's box tree), copied to
  `sim/`; paths changed to this folder (`lc/` cache, `shm/`, `tmp/`), compressor `sim/dxt32f` + `pasm/pasm.exe` (agentB's
  freestanding build, copied), `vr.csv` = vert.csv, `or.csv` = objn.csv (unit normals), page names `5multi05` with page index - 1.
  Scene, retail pages and the built control from agentC (same SceneDump as UNPASM mesh-wip tools/cloud-fitter/exact/scene).
- Check on pasm's own r5-b bake (the current file, d8ab17d): the model's uncompressed pages differ from pasm's in **45 texels of
  3.1 M** (0005: 0, 0025: 3, 0035: 37, 0045: 5; never by more than 1). Whole-page forecast **73,247** vs pasm's **73,251**
  (`cnt`, all blocks: 73,238). 14 blocks hold those texels (tmp/ghost.txt).

## 2. What was found
1. **Research 4's 28 lamps are float-for-float copies** of wewrresrch4.txt (checked as f32). The other two "Research 4" lines are
   the computed west blue pair (mirror of the east pair). R4 strengths are sharp: +-2% on any of R4_10..23 is worse every time.
2. **The 16 warm fill lights are one designers' ring.** Gauss-Newton (`sim/gn`) with the 14 fills of agentC's set plus lmfit019
   and lmpipe2 sharing one colour and power, then freeing the spots, then imposing a mirror: they settle at one height and
   on a circle. Final form: 16 omnis every **22.5 deg** on a circle of radius **178.26** at **y = -133.515**, centre
   **(-61.593, -126.53)**, turn 0, all with the same power and colour (`ring.py`; angle of each light in `ring.angles`).
   Each step of evidence: grouped power 74,447 with 14 fewer numbers; common height -133.48 beats free heights; mirror pairs
   13,137 -> 8,123; the exact ring 7,790 -> 3,236 with only the ring's 5 numbers; placed objects 1,168 -> 88 corners off.
   Height and power are very sharp (+-0.3 in y: +1,300 bytes; +-0.1% power: +1,800).
3. **All 20 other fitted lights are not real** (the 13 spots and lmfit029/039/041/083/103/104, lmpipe1 and lmkeep lights the old
   fits used as patches). With the ring in place they fit to near zero power, and removing all of them is better (5,781 ->
   4,392 after the ring's colour/power refit). Research 4's 39 lamps that we05 lacks: each one added is worse (+40 .. +555).
4. **Ring light numbers** (sky off; fine scans): per-channel strength known to ~0.01% (r, g), 0.03% (b). Searching designers'
   values (radius, strength 0.05 steps, colour k/255, through pasm's rcp/rsqrt): **r x i = 165 with colour 247/246/188**
   (0.968627453 0.964705884 0.737254918) fits; written as **r 165, i 1**. r 82.5 i 2, r 110 i 1.5, r 220 i 0.75, r 500-capped
   i 0.33 give identical bytes; radius below ~75 is cut by the light's box (worse). 255/254/194-like continuous colours are
   the same ratio.
5. **Jump pads**: the compiled JumpPad Light colour exactly (55/249/68 /255) with **r x i = 75**: r 100 i 0.75 (r 80 i 0.9375 and
   r 150 i 0.5 identical bytes; r 75 i 1 differs by the rcp/rsqrt rounding, +19). Was 0.94 x r80 (=75.2).
6. **West blue pair**: agentA's exact mirror positions are ~0.5 off: free fit moves them to (-240.376, 2.584) and
   (-263.145, -38.365) at the same y -185.872818; a rigid move of the pair scores the same as free (1,897 vs 1,895), but no
   mirror/rotation about the dyn twin reproduces it (best 2,914). Kept as fitted in cand1; cand2 keeps agentA's mirror.
7. **Sky**: the fitted sky (horizon blue 62) is not in retail: horizon blue 0 is better by ~570-600 bytes at every stage
   (1,895 -> 1,283; 1,164 -> 612 at the end). Research 4 has no sky. The sky is in `#! aid` lines, which this brief says stay
   identical, so the candidates keep it; `sky0/` shows the same lights with only that one `#!` line changed (612).
8. Bounce is right (scaling its radiance 0.95/1.05 is worse). Ambient exact (Research 4's).

## 3. What is left (sky off, 612 bytes, 233 blocks)
Scattered small blocks, many near the lower jump pads (y -281) and under the R4 r500 lamps. Annealing the ring lights one by
one gains 14 bytes, GN on single ring positions 18: the ring is right as a ring. The jump pads and the west pair do not move
in anneal/GN. Not found yet: what makes the last blocks; candidates are the jump pads' own geometry/lights (a red excess of
+1.4 levels at (80,-280,-120) near lmfit010), and the 14 blocks the model itself gets wrong vs pasm.

## 4. Tools added here
- `sim/gn2.cpp`: gn plus `YC=1` (one shared height for the first group), `MX=pairs.txt` (mirror pairs in x, shared axis),
  `FIXG=1` (first group's places fixed; its shared colour/power still free).
- `sim/grp.cpp` (per-block residual split by R4 / jump pads / other lights), `sim/bsc.cpp` (bounce scale test),
  `sim/ks.cpp` (designers' radius/strength/colour search through pasm's light setup).
- `ring.py`, `ringfit.py` (ring centre/height/radius/turn), `ringfit2.py` (+ power and colour), `mkcand2.py` (writes R4 lines
  by order, so the moved west pair is written; unchanged lines stay byte-identical), `mkall2.sh` (candidate + checks + build +
  forecast from built lights), `ghostmk.py`, `cleanlc.sh`. `lt.cnt` honours `AID=` and empties `lc/` above 1.5 GB.
- Light lists: `L/` (w0 = current file with R4 renamed R4_01..30; k3 = cand1; k3m = cand2; s5 = sky-off fit).

## 5. Incident
The energy cache (`lc/`, every new light position is a new 3 MB file) grew to 9.4 GB around 15:45Z and **filled the disk**
(0 bytes free) for a short time before I noticed (a `cnt` run failed). I emptied it at once (9.4 GB free again) and added the
1.5 GB guard. Wine/pasm processes were still running afterwards (checked with `ps` only); whoever runs pasm may want to
check that no bake was writing at ~15:40-15:50Z.
