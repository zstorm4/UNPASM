# lampK notes: lamp refit of we02multi02 from pasm r46-b (Dec 23, 14:00-16:05)

Nothing baked, committed, pushed or installed; pasm/Wine untouched. Work only in this folder.

## Setup (all rebuilt for r46-b)
scripts/ = lampJ's scripts retargeted (lampK paths, r46-b master/.lmv, r46 source, scorer_r46b.pkl, vpasm46.csv, grade4's vr_..._r46-b.csv).
- vpasm46.csv: pasm r46-b's vertex colours, `lmbake ... -vertsamples 1 -vertdump` with one dummy far lamp (runs/one.lights).
- Checks: scorer by triangle 3.1801 (pasm r46-b exactly), texel proxy 2.713 (grader 2.723), vrcolors 1.5052 (exact).
- runs/base.ld = simulator on the current file (r46-b master); fittable = lampJ's rule minus strictfreeze.txt minus lmshoot (fitlist.txt, 146).

## What happened
1. Round 1 (lampJ method, forward differences, moves <= 0.5 step): linear 3.035, simulated 3.194 (worse). Cause (scripts/kwho.py): tiny moves of
   lamps sitting almost in the plane of a surface they light (grazing light ~ plane distance): lmfit155 moved 0.005 in y -> tri 1668 +27 levels,
   lmfit153 y +0.055 -> tri 14745 -49. A step-sized derivative cannot see this. Added: minus-step copies (mkpertm.py) -> central differences in
   jfit.py; tiny-move copies (mkpertt.py, ksens.py) - per-texel non-linearity is ~1 for most lamps (shadow edges), so not a usable filter.
2. Fix that worked: exact per-lamp selection. Direct light is per light, so (candidate sim - base sim) for each lamp is that lamp's exact change.
   kexact.py builds those columns from several simulated candidates (same rows, post operator, bounce coupling, saturation mask as jfit);
   kselect.py picks per lamp one candidate's line or keeps the current one (coordinate descent on the quadratic model, shot-margin
   constrained). Model matched the sim to 0.003-0.02 by triangle.
3. Vertex-lit is a mean-absolute measure: least squares on its rows made it worse when weighted up (a few rows with |error| > 20 dominate).
   jsolve.py now uses IRLS weights 1/max(|r|,2) (exact L1 at the current state) and gives no derivative to channels where pasm's row is
   already 255; with that, vertex-lit improves in every round.
4. Rounds: s1 (strength only, all lamps) 3.114; x1 = select(r1, s1) 3.083; round 2 from x1 (central differences): qa (moves <= 0.25 step)
   2.921, qb (0.5 step) 2.911, qc (strength, range -0.9..+2) 3.067; x2 = select(qa,qb,qc) 2.931 (vertex-lit 1.431); round 3 from qb:
   wa 2.936, wb 2.937, we (45 lamps at their step limit allowed 1 step / radius 20%) 2.947 (best texels 2.543, vertex-lit 1.380);
   x3 = select(wa,wb,we) 2.898 / 2.552 / 1.374.
5. lmshoot5: jsolve's default only froze its position, so its strength had been fitted (0.85 instead of 1.00) in qb/x3/we/s1. Put back:
   x3 -> 2.911 / 2.556 / 1.459 (vertex-lit leans on lmshoot5); we -> 2.981 with vertex-lit 1.579 (worse than base: rejected).
   Refit with lmshoot and lmshoot5 fully fixed (no minus copies): zs (strength) 2.901, zm (moves <= 0.25) 2.993;
   x4 = select(zm,zs) 2.900 / 2.548 / 1.403 = cand1. Round gains had stalled (x3 -> x4 0.01), so stopped.
   cand2 = x2 (lmshoot5 never changed there), cand3 = s1 with lmshoot5 put back (strength/colour only).

## Add or remove a lamp? (evidence)
- Lamps at the strength bounds: only dslot09b (all channels at -60%, intensity already 0.027) and lmfit074 (blue -60%, intensity 0.046):
  both are weak; removing them is worth ~0.000 by the model. lmfit061/135/141 want +100%; allowing up to +200% (qc) gained 0.02 by
  triangle with vertex-lit worse, so no missing lamp shows there.
- Largest remaining error cell (5.8% of by-triangle squared error): tri 1769 at (24,16,-8), map 1, a 20-unit sliver triangle (0.2 wide);
  retail 98-107 / 173-202 against ours ~52/92 on three of its points, 43/76 matching on the fourth: a texel-layout effect on a sliver, not a lamp.
- Other top cells (around lmfit008/156, lmfit161/162 near pad 0 - frozen, lmfit153) have mean signed error < 7 levels: no cluster that one
  added or removed lamp explains. So no lamp added or removed.

## Incident
At ~15:50 my perturbation files filled the disk (no space left); deleted only my own intermediate files in lampK/runs and lampK/try
(12 GB freed). Anything else writing to / around 15:46-15:51 may have failed.

## Scripts added (scripts/)
mkpertm.py (minus-step copies), mkpertt.py + ksens.py (tiny-move check), kwho.py (per-light change on given triangles), kdist.py / kplane.py
(lamp to surface / plane distances: lampdist.txt, lampplane.txt), kexact.py + kselect.py (exact per-lamp selection), kresid.py (error
clusters), kcheck.py (byte check incl. frozen lamps), ksim.sh (sim + verify). jsolve.py: vl1/vd/vsat (vertex-lit L1), curvmax, excp, fixall,
big/bigp/bigr (larger bounds for listed lamps). jfit.py: optional 6th arg minus-step sim (central differences), 5th arg '-' = no current state.
Tries: try/<tag>/ (data file, verify.txt; sims deleted for space). Solutions runs/*.sol, logs runs/*.txt.
