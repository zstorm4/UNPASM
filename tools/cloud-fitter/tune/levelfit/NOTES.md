# lampJ notes: whole-level lamp refit of we02multi02 against pasm r44-b (Dec 23)

Everything is in /home/user/work/we02/swarm/lampJ. Nothing baked, committed, pushed or installed; pasm and Wine untouched.

## Method
1. Base: the fixed simulator (UNPASM 7cc8ab9 build, PASMRASTER=1, -bounce, -samples 1000000, -vertsamples 1, UNPASM_LOCAL=pasm's Local,
   r44-b master + r44 source) on every lamp of the data file, `-ldump -ldumponly` (scripts/simcand.sh, 76 s). runs/base.ld.
2. Derivatives: one run with every lamp plus four copies of each fittable lamp moved +step in x, y, z (step = 0.03 r, 0.1..1.5) and with
   radius x1.1 (scripts/mkpert.py, ~5 min for 961 lights). Direct light is per-light, so copy - original is that lamp's derivative.
3. Linear model (scripts/jfit.py): per fittable lamp 7 columns (R/G/B scale, x/y/z step, radius 10% step). Each column = the raw texel
   change through pasm's grow + 3x3 blur as one sparse operator, sampled at
   - score.py's 4 points per triangle (by triangle),
   - lmmap's own sample points rebuilt from the .lmv (all texels; scripts/mktex.py, 527k points, reproduces 3.097 vs grade4 3.107),
   - the grader's vrcolors rows matched to the vertex samples (scripts/mkvr.py; reproduces 2.027 exactly).
   pasm's single shot: its colour scales with the shooter texel's radiance, so every column also carries bounce x (column's change at the
   shooter texel / shooter radiance). Texel-channels whose base raw value is saturated (>= 255) get zero derivative (this was the
   difference between a useless first linear model, 3.651 forecast / 3.757 simulated, and one that matched: 3.551 / 3.551).
4. Solve (scripts/jsolve.py): ridge least squares with bounds (scale -0.6..+1.0, move <= 0.5 step, radius <= 1 step per round), measures
   weighted by 1/(N x base score^2) (by triangle 1, texels 0.5, vrcolors 0.5). Constraints: lmshoot fixed; the shooter texel must stay
   >= 1.12 x each of the 39 next-hottest texels (penalty). Re-linearise around each simulated result (new pert run), 3-4 rounds.
5. Every candidate re-simulated in full and scored by scripts/jverify.py (pasm r44-b + exact post(sim cand) - post(sim base)).
6. Graded sets: greedy forward lamp selection on the quadratic model (scripts/jgreedy.py), then a bounded solve restricted to the first
   N lamps, re-linearised once (N = 25, 60).

## Findings
- The scale-only fit alone (all lamps, one linear round) is worth 3.746 -> 3.551 by triangle, 3.097 -> 2.985 texels, 2.027 -> 1.923
  vertex-lit, and the simulation matched the linear forecast to 0.001. Positions/radii add as much again but are strongly non-linear
  (a 1.5-step move forecast 3.65 and simulated 3.76): keep moves to <= 0.5 step per round and re-linearise.
- The bounce shot switched texels twice in unconstrained fits (lmshoot dimmed/moved, or lmshoot5 moved so a texel beside its own became
  the hottest): by triangle jumped to 4.6-4.9 and texels to 4.8-5.3. A single "next hottest" texel constraint is not enough: constrain
  against the top ~40 texels and do not move lmshoot5 (or lmshoot).
- Radius in pasm's lightmap pass is not a reach: direct light is cos/(pi d^2) x 2.85 r, cut only by a box of +-5.7 r. So "radius" is
  mostly a strength multiplier, and a lamp of radius 55 still adds ~3 levels at 60 units. Keeping a changed lamp's radius sphere away
  from the placed objects (what was first tried) does not keep its light away from them.
- Placed objects: an unshadowed model of the pads' vertices (scripts/jobj.py, from `lmtools vrdiff -dump`, objs_r44b.csv) does NOT
  reproduce pasm's pad colours (many vertices are 255 or 16 where it says otherwise), so it cannot forecast vrdiff. Instead: the
  lightmap score points within 12 units of each pad (9 and 8 points) as a proxy, scripts/padlamps.py lists every lamp with >= 0.4 level
  there (35 lamps incl. lmfit001-004, lmvtx01/01m/02, lmvtx13), those are put back to their current lines and not fitted
  (strictfreeze.txt), and scripts/padwho.py checks what still changes there. All four candidates: change 0.00 at both pads.
  Freezing them cost ~0.06 by triangle and ~0.09 texels against the unfrozen fit (3.176 / 2.691).
- Linear vs simulated after the saturation fix: 0.00-0.08 by triangle per round (round 1 0.001, round 3 0.04, last round 0.08); the simulation always gave a little less than forecast.
- Map 12 (the west room frame/ceiling) does not improve in the full fit (4.479 -> 4.491) once the pad lamps are frozen; map 15 (east/west
  arches) drops 9.99 -> 6.12.

## Scripts (scripts/)
simcand.sh (sim run), mkpert.py (derivative lights file, optional lamp list), mkscorer.py / mktex.py / mkvr.py (measure proxies),
jlib.py (shared: measures, pad check, shooter), jfit.py (linear model; 5th arg = current state's sim), jsolve.py, jgreedy.py,
japply.py (solution -> data file, only lamp lines rewritten), trysol.sh (apply + sim + verify), jverify.py, jdiag.py (linear vs sim),
jcheck.py (byte check + change list), jrevert.py, jpatch.py, padlamps.py, padwho.py, jobj.py, jrank.py.
Tries: try/<tag>_<subset>/ (data file, sim.ld, verify.txt). Candidates: candN/we02multi02.txt, verify.txt, changes.txt.
Provenance: cand1 = try/s4_all (s1k_all -> s2q_all -> s3r_all -> s3rp (lmfit153 radius back) -> s3rp_w (35 pad lamps back) -> s4);
cand2 = try/b60_all_w; cand3 = try/a25_all_w; cand4 = try/s1k_all_w.
