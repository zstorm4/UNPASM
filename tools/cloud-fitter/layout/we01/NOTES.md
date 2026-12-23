# agentD (we01multi01) placement search: tools and findings
Tools in tools/ (copied from we08 agentB / we05 agentA and adapted; all Python, read committed/pkp.csv = lmtools-pk lmpack -out of
the base build, and committed/store/we01multi01.txt = the current data file):
- fsim.py/fsim2.py: Python packer. we01: one lumel 0.6 for all volumes, pages per volume from tools/pages.txt (base lmpack log);
  STRICT: a volume scores -2 if its charts also fit the page before retail's in pasm's doubling order (WxW -> Wx(W/2) -> ...),
  -1 if they no longer fit retail's page (lumel would double). Reproduces lmpack on base (6971) and every candidate exactly.
  fsim2 forms: code 1 = "#! apetris -turn" of a front (corners 0,1 swapped, normal negated, identity becomes retail's back).
- w01.py: writer. Compiled material of each built material by geometry (tools/cmat.pkl; no constant offset on we01), twins as in
  w05/w08 plus a split for identical-geometry fronts (1.19.0.202/223). "#! backs volNN m" uses the BUILT material index and goes
  after the last order line (we01 has no "#! turnfold"). Turns become "#! apetris -turn volNN m t,..." in the decompiled numbering
  (tools/umap.pkl from tools/umap.py: built (vol,mat,tri) -> material/triangle of a build with no order lines; e.g. built 19:13 =
  apetris vol19 12, built 11:13 tri 0 = apetris vol11 12 tri 2). Untouched order tokens stay byte-identical.
- mk.py outdir state.pkl...: merge per-volume states, write, build, lmpack-check (bld.sh); prints fsim then lmpack per volume and
  flags a page that differs from retail's.
- fix.py vol out.pkl minutes: greedy single-triangle moves around the first off chart (fixed vols 3, 4, 13; part of 5).
- rgeo.py vol: retail chart sequence by replaying the skyline over retail's boxes (DFS), sections (material, front/back) monotone.
  RELAX=1 lets a two-sided material's fronts and backs interleave and writes <out>.turn: fronts whose retail BACK chart comes
  before the FRONT chart, i.e. retail's source had that face the other way round -> needs "#! apetris -turn".
- rcon.py vol out.pkl minutes [init.pkl..] (env SEQ=rgeo pickle, TURN=turn set, RESUME=out.pkl.seq): builds the order chart by chart
  along retail's sequence, checking each step with the full simulator (leading charts must equal retail's charts, members and
  texels). Each section's order = placed charts (seed; members either left where they are, 'stay', or right after the seed) then the
  rest. When a chart won't form: member order variants, back rotations ("t.r"), then pinning/pushing up to 3 nearby triangles
  (focus on triangles our flood adds or misses). Links depend on the order (3-link cap, later writers overwrite an edge slot), so
  every step is simulated. Other volumes must not lose.
- dv.py vol [state..]: our chart sequence with placements and ok flags. t_base.py: fsim vs base.
Findings:
- vol 11, 19 and 1 first-off charts are two-sided faces whose BACK chart retail packs first (compiled 11.12 faces 0,1,4,5;
  19.12 faces 4,5; 1.15 faces 2,3,6,7,10,11): fixed by "#! apetris -turn" (lmpack counts them at retail's texels then).
- vol 0 chart {1:36} (a sliver, corners C,A,A) and vol 16 chart {4:76,4:77} (without 4:78) can't form with any order I found: the
  link that pulls the extra triangle in is always made (the 3-link cap can't be filled first). Left as base/prefix.
- vol 5: one retail chart (built 5:6 tris 16-19 at (290,57)) never fits the skyline replay; vol 5 stops at chart 77 (back of built
  5:14 tri 0 alone): its links run through vol 1's two-sided 1:22 (earlier in pasm's order), so it depends on vol 1's order.
- vol 1 stops at chart 265 of 459: retail joins the generated backs of turned faces 2,3 of built 1:16 ({2f,3f} at (132,406)). The
  back 2f is always full (own front 2b, 3b, 11b) before it scans, and 3f can only link it if 3f precedes 2f and 2b is full first,
  which needs 11f before 3f in the back order (11f would then seed its own chart early). No front order of 2,3,8,9,10,11 forms it
  (tools/t16_chart.py, t16_forder.py, t16_borders.py; tools/trace_links.py prints who writes which link slot). 757 vol-1 triangles sit behind this one chart.
- vol 19 stops at chart 182 of 194 (backs 4,5,6 of built 19:19 as one chart): 3 triangles off, front/back order and back rotation
  searches found nothing that keeps the earlier charts.
Candidate makeup (state pickles, merge with tools/mk.py): cand1 = fix_v3 fix_v4 fix_v13 rc_v14b rc_v15c rc_v16c rc_v5t rc_v11t
d_v19 d_v1; cand2 = the first seven; cand3 = rc_v11t d_v19 d_v1. Turn sets in rgeoR_v<vol>.pkl.turn.
- vol 15's new order costs vol 16 (73 -> 52 alone); the vol 16 replay from vol 15's order gets 78.
