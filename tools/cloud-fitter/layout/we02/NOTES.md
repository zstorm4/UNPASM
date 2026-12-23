# agentF (we02multi02) placement search: method and scripts (Dec 23)

All scripts in tools/ (run from this folder). committed -> base (the current data file built with lmtools-main;
base/pkx.csv = lmtools-pk lmpack -out of that build, with corners, links and normals).
Copied from we04/swarm/agentE/tools (fsim, rep, rorder, fastnb, rseqf/rseqg/rseqc, rchart, ret1, w08) and adapted:

- fsim.py: we02 lumel f32(0.1f*4) = 0.4, vols 1 and 12 doubled (0.8); pages = retail's per volume
  (vol 12 retail 1024x1024 while every build, base included, packs it in 1024x512; texels are the same).
  STRICT also checks the 0.4 / 1024x1024 fit for the doubled volumes. Reproduces lmpack exactly (base 7730).
- eng.py: fast evaluator. The neighbour pass is a small C function (tools/c/links.c, built with the system gcc into
  tools/c/liblinks.so; nothing installed) over the whole level, ~2 ms; charts / pack / retail check in Python per
  volume (vol 1 ~150 ms, small volumes ~20 ms). Same numbers as fsim and lmpack on base and every candidate.
  Duplicate geometry: lmpack matches a triangle to the NEAREST master copy, so eng also accepts every master copy
  position seen in probe builds (dupmu.pkl), else counts would be off for duplicated triangles (vols 1, 8, 9, 10).
- dupmu.py / probe.py: probe builds (orders of the duplicate-holding materials reversed/shuffled/rotated; probes/pN)
  and lmtools-pk -out of each; dupmu.py collects every master position lmpack reported per duplicated triangle
  (134 of 344 duplicate keys fully resolved).
- rseqd2.py vol W H L [nodes]: retail chart order by replaying the skyline (DFS, small backtracking), with
  (a) seed materials monotone (charts are seeded by their lowest-T-index member; materials are contiguous in T),
  (b) duplicate-geometry groups split into copies; the copy pkx shows keeps its texels, other copies take the
      position found by the probes, else go where the replay needs a box that overlaps no known retail box.
  Full replays: vols 2, 3, 4, 6, 12. Partial (prefix): vol 1 359/1109, vol 8 77/190, vol 9 332/449, vol 10 59/87.
- rseed.py vol out.pkl iters [init..]: material orders from the retail sequence, each chart's members in a row with
  the seed first (the member whose flood over our links, triangles not yet taken, gives exactly retail's chart);
  repeated with the new links. LOOK=n tries seeding one of the next n charts first when a chart has no exact seed.
  This completed vol 12 (1509/1509, all 281 seeds exact).
- turns.py vol out.pkl: "#! apetris -turn" for every two-sided front whose back retail packs first (vol 3 mat 6,
  vol 12 mat 12).
- gs.py vol out minutes [init..]: greedy frontier search with the engine: moves = single triangle to positions near
  the frontier charts (WIN), whole-chart blocks (our first off chart / retail chart there) to many positions, single and
  group turns (TURN=1); objective (other volumes whose links changed keep their counts, first chart off retail's place,
  triangles at place); candidates also come from the first retail charts that none of our earlier charts matches
  (finds charts our order put elsewhere; MAXMISS/MAXCAND cap them); PART=1 adds the link partners of the first off
  chart's members; OBJ=dist adds the chart-set distance to retail's charts near the frontier; FIRSTIMP=1 takes the
  first move that advances the frontier; also keeps the best-total state (*_tot.pkl). Completed vols 3, 4 and 2.
  Only the volumes whose links a move changed are re-evaluated (gid-level link arrays compared).
- rw.py: random walk on the first positions of one material (tried on vol 10 mat 4; nothing found).
- ret1.py / rchart.py: every material in retail chart order (members in our order): completed vol 6.
- w02.py: writer. w08.write (untouched order tokens byte-identical) with the compiled material of each lmpack
  material by geometry (ct_retail.txt = lmtools orderdiag <mst> we02multi02 <wld> -ct, kept in this folder only),
  duplicate twins given tokens in base position order, turns written as "#! apetris -turn volNN <m> <pre-order idx>"
  after the sha256 line. we02: apetris material = lmpack material (checked by a build, tt5/tt6), triangle index =
  pre-order index from a build without order lines (noord/, premap.py -> premap.pkl).
  Materials whose order tokens don't map (lmpack 8.6 shares compiled 8.5) are skipped with a log line.
- pin.py: puts fronts the writer can't place (duplicates shared with another lmpack material, the one untokened copy
  in 8.5) back at their base index. Vol 8 still differs from the state at 17 positions (the untokened copy of 8.5:570
  is placed by unpasm, not by the order lines): sim 372, lmpack 336.
- mk.py outdir state.pkl...: merge, write, build (bld.sh, lmtools-main), lmpack -check. cmpok.py: per-volume
  gained/lost between two pkx.csv (identity = corners + side, duplicates by count). ordcmp.py: built order vs state.
- dg.py / dg2.py: our charts vs retail's around the first off chart.

Findings (we02):
- Vol 3 mat 6 and vol 12 mat 12 (two-sided): retail packs the backs of some faces first -> "#! apetris -turn".
  Vol 3 chart 20 is mat 4 + the backs of mat 6 (crosses materials).
- Vol 12: with the turns and seeded retail order every chart is retail's (page stays 1024x512 as in base).
- Vol 1 blocked at chart 47: retail's {4:124,126,127} can't form because 4:124's three partners (28:8, 4:127,
  4:145) always link (no triangle there has more than 3 partners) and 28:8 / 4:145 pass the normal test; retail must
  have seeded {4:125,130-134,12:0-1,28:0-15} first, but that chart can't form either (4:125 always links 4:142).
  No order of these found; 4172 vol-1 triangles sit behind it.
- Vol 2: the plain frontier search stopped at chart 227 of 370 ({9:769,770} pulled in 9:781/782). It was completed
  (2158/2158, 0 lost) by gs.py with OBJ=dist PART=1 (chart-set distance to retail's charts near the frontier, and the
  link partners of the first off chart's members as move candidates): from runs/g2p.pkl, 15 iterations, ~6 min.
- Vols 8, 9, 10 hold many duplicate triangles (same corners, same side; up to 3 copies), which the replay can't
  place without the master's copy positions; the partial orders still gained vol 8 +260, vol 10 +27 (0 lost).
