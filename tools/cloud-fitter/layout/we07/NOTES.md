# agentC tools (we07multi07 placement search, Dec 22)
All in this folder. Base build: base/ (current data file), sim csv from lmtools-sim (xyz, neighbour columns).
- s7.py: Python copy of lmtools lmpack for we07 (nofold: no generated backs). State = material blocks of [row, rot];
  row = row id of base/sim.csv, rot r = corners start at old corner r. Reproduces lmpack exactly on base (6339) and
  neighbours equal lmtools-sim's e0..e2 columns for every triangle. Includes EdgeMatch sphere test.
- fast7.py: incremental neighbours: links only form inside a connected component of the partner graph (266 comps,
  largest 614), so a move recomputes only its components (~5-10 ms per evaluation instead of ~150 ms).
- ret.py / ret2.py: retail charts from retail texels (offset along each triangle's own axis, split by edge
  connectivity), ordered by the old retail chart order (we07/sim/ord_nf.pkl) matched by box place -> ret2.pkl.
- premap.py: base row -> pre-order decompiled (vol, material, triangle) from a build with the "#! order" lines removed
  (noord/). "#! apetris" edits run BEFORE the order is applied, so their indices are the pre-order ones.
- w7.py: writer. State -> "#! order" lines (slot reassignment by geometry, as we07/sim/convert.py) + apetris pairs for
  rotations: r=1 "-turn" then "-flip", r=2 "-flip" then "-turn" (verified in a build: corners rotate, normals unchanged).
- bld.sh <dir>: build dir/store, lmpack -check (main) + lmtools-sim -out sim.csv.
- cmpok.py a.csv b.csv: per-triangle gained/lost at retail texels (identity = rotation-invariant corner key).
- tokdiff.py: which volumes' order slots changed between two data files.
- gs3.py: greedy search on the retail chart-order prefix (first sim chart != retail chart k), moves inside blocks,
  rotations, 7-element local permutations, wide single moves, beam of pairs; rejects steps that change another volume's
  charts unless that volume keeps every at-place triangle.
- gs4.py: same moves, objective = (first chart off retail's place, triangles in charts at place) with a cached skyline;
  keeps lucky placements that the order-prefix objective throws away (vol 1/6).
- diag.py / probe.py / bperm7.py: inspect the first wrong chart, links (E) and exhaustive local permutations.
- gs5.py: gs4 + a local link objective (joinable links into another retail chart, and retail charts split under the
  current links) so moves that cut one of several bad links are accepted; macro moves 'chart' (move a whole next
  retail chart before the frontier chart's seed, optional corner turn of its first triangle) and 'defer' (move the
  frontier chart after the last triangle of an earlier retail chart). Env: ALLOWLOSS=1 (frontier may advance while
  losing lucky placements; *_noloss.pkl still kept), NOFOREIGN=1 (skip other-volume protection).
- sa.py: focused annealing at the frontier (rows of the next retail charts and their partners), same objective.
- comb.py: combine per-volume states into one state; why.py: frontier diagnosis (which retail charts are missing).
Findings (we07):
- Rotations are expressible: "#! apetris -turn" then "-flip" on the same triangle = corners start one on (r=1),
  "-flip" then "-turn" = r=2; normals unchanged. apetris indices are pre-order (data file without "#! order" lines).
- Stuck patterns: (a) one edge shared by 3+ triangles (overlapping triangles in another material, e.g. vol05 m10 t36 over
  m6 t119/t120; front/back pairs): the last writer on that edge decides, so several triangles' relative order must
  change together; (b) retail chart order needs many small charts' seeds before an earlier-seeded chart (vol 1 ret
  502-564, vol 4 ret 146-153): macro moves help but lose lucky placements on the way; (c) cross-volume partners (vol 4/5,
  2/5, 1/6, 5/6) couple searches: a vol 4 fix changes vol 5 links.
- chain.sh: alternate gs5 (until stuck) and sa.py (200 s) for a volume; prune.py: undo corner turns not needed;
  evalv.py: one volume's blocks on the base state, count and losses vs base; brute5.py: exhaustive perms of two row
  sets x corner turns (vol 5 fan test: no fix inside those 6+2 rows).
Results: vol 6 reached 2047/2047 (gs5 + chart macros + sa), and again with no corner turns (NOROT=1) from a
state with the turns removed. Corner turns were never needed in the final states (prune.py removed all of them).
Remaining frontiers (first chart off retail's place, retail order index):
- vol 5 at ret 385: chart {m16 t?, 8873} + five m21 triangles needs 8873's edge (corners 0-1) to end on 9329, but that
  edge is shared by 4 more triangles (8828, 8870 in m16; 9329, 9335 in m21; the back 8823): exactly two earlier m16
  links must reach 8873 before its turn, which depends on second-level partners' caps.
- vol 2 at ret 83: chart {4806,4807} (backs of chart 54's fronts) must be seeded before 4830; moving those backs
  rewrites chart 54's links.
- vol 4 at ret ~156: many 1-2 triangle charts (ret 146-153) must be seeded before {6844,6854}; each move changes vol 5
  links (vol 4/5 share 187 edges).
- vol 1 at ret ~570: dozens of small charts precede a 37-triangle chart (ret 613) seeded early; advancing loses lucky
  placements after the frontier (35-80 triangles) before it gains.
Final (00:40): cand1 7469 (0 lost), cand2 8008 (11 lost in vol 1), both "#! order" lines only; checked with
lmtools-main and lmtools-pk lmpack. Search states: cand*/state.pkl (s7 state format). Corner turns ("#! apetris
-turn/-flip") were never needed in the end. Vol 4 search changes vol 5 links (187 shared edges), so vol 4 and 5 have
to be searched together next (gs5 with REF = the combined state, as runs/j4 did, gained only +4 with 5 lost).
