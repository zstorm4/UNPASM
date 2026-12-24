# lampN notes: lamp refit of we02multi02 on the new layout (volume 1 at retail's texels), from pasm r52-c (Dec 23 23:40 - Dec 24 01:25)

Nothing was baked, committed, pushed or installed, and pasm and Wine weren't touched. All work is in this folder. Big intermediates
(sim dumps, their .npz caches, model pickles) were deleted as I went; disk is back to ~13 GB free. Sims are regenerated with
scripts/simcand.sh (76 s each).

## Setup (rebuilt for r52-c)
scripts/ = lampK's scripts, retargeted: lampN paths, the r52-c master/.lmv, the r52 source, scorer_r52c.pkl, vpasm52.csv, and grade4's
vr_we02multi02_r52-c.csv. Map sizes and the triangle count (15083) are the same as r46-b, so simlib's SIZES still holds.
- Checks: the scorer's by triangle is 2.7168 (= pasm r52-c), the texel proxy 2.418 (grader 2.428), vrcolors 1.3602 (exact).
- vpasm52.csv: pasm r52-c's vertex colours (`-vertsamples 1 -vertdump` with runs/one.lights); positions match lampH/vpos.npy exactly.
- fitlist.txt: lampK's list minus lmshoot/lmshoot5/strictfreeze (148). jfit/kopt also drop lamps whose radius sphere comes within 4
  units of a pad (145 fittable).

## Rounds
1. lampK's method, central differences (pert1/pertm1): s1 (strength), qa (moves <= 0.25 step), qb (<= 0.5 step). The linear forecasts
   were small (s1 2.700, qa 2.682, qb 2.679). Simulated: s1 2.7047, but qa 2.760 and qb 2.761 (worse: the same non-linearity lampK saw).
   kexact + kselect over (qa, qb, s1) gave x1 = 2.6906 / 2.4076 / 1.3232 (model 2.6909).
2. New: scripts/kopt.py, an exact option search. Each option is an exactly simulated variant of one lamp: its current line, or a copy
   in a pert run moved +-1 step / +-0.5 step on one axis, or with radius x1.1 / x0.9. Direct light is linear in intensity, so each option
   also gets its best per-channel strength (closed form per channel, bounded 0.4-2.0x). Coordinate descent over lamps uses the lampK
   model (post operator, shot scaled by the shooter texel, saturated texels frozen, vertex-lit IRLS L1 weights, shot-margin check).
   o2 = 2.6824 / 2.3956 / 1.2964 (model 2.6782).
3. kopt from o2 with +-1, +-0.5 and +-2 steps and radius x1.1/0.9/1.25/0.8 (scripts/mkpertg.py): o3 = 2.6680 / 2.3859 / 1.2633
   (model 2.6629). But lmfit066 changed light near pad 1 (raw 0.6, one score point by 1 level), so it was put back (o3f 2.6696 /
   2.3906 / 1.3143). A strength-only kopt pass with lmfit066 banned then gave o3s 2.6680 / 2.3909 / 1.3113 = cand1.
Gains per round in simulated by triangle: 0.026, 0.008, 0.014. That has stalled at about the 0.02 threshold, so I stopped there.

## Findings
- The lamps were already close to their optimum on the new layout. The remaining error is shape, not level: the 8-unit cells
  (scripts/kresid.py) have mean signed error under 7 levels. The top cell is still the map-1 sliver tri at (24,16,-8) (6.5%, texel layout).
  The next biggest cells are around lmfit008/156 (map 1, 4.4%), lmfit044, and lmfit161/162 (frozen, pad 0). No cluster that one added or
  removed lamp would explain, so I added and removed nothing.
- kselect started from the base state (the old approach) gets stuck: from zero it finds 2.680, while taking every o3 change and
  removing one gives 2.669. So for selections, start from the full round, or use kopt.
- The strength-only model misses texels by ~0.008: forecast 2.408-2.412, simulated 2.416-2.420. This is very probably pasm's floor of 16,
  which the linear model ignores (55% of samples are 8-31). kopt strength-only with a higher vertex weight (try/sw) made texels and vertex-lit
  worse in the sim. jsolve's s1 is the strength-only result where all three measures improve (cand3).
- lmfit155 (grazing, 0.01 from a plane) is the only lamp behind map 6 getting worse. Its move is +0.008 by triangle and -0.003 texels.
- lmfit066 is valuable for vertex-lit (~0.05). It sits ~38 units from pad 1, but its light reaches that pad's texels (0.6 raw levels
  for a +35% change). If the objects measure allows it, lmfit066 is the place to gain more vertex-lit; otherwise add it to the freeze list.

## Scripts added
kopt.py (exact option search with per-channel strength, ban=, only=, strengthonly=, movecost=), mkperth.py / mkpertg.py (option copies),
kselect.py cost= (penalty per changed lamp). The others are as in lampK, retargeted.
Tries are in try/<tag>/ (data file, verify.txt; for the chosen ones also changes.txt); kopt choices are in try/<tag>/we02multi02.txt.choice.
