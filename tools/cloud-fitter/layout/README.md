# Lightmap layout search (we06, Dec 20)

pasm places each triangle in the lightmaps from the triangle order (`#! order` lines) and the two-sided backs (`#! backs` lines) of the data file. Triangles off retail's texels lose the shared-compressor block matches, so for we06 about 27% of the error sat on volume 2 and 3 triangles off place. These scripts search those lines, checked against retail's texels with `lmtools lmpack <wld> -check <retail mst> <world>` (exact against pasm's bakes since e881b81).

- `a8/`: first pass. `rep.py` is a Python copy of lmpack's neighbour and chart rules; `est.py` estimates a score from per-triangle placement (it overstates gains: it said 2.856 for a candidate that baked 2.889); `bsearch.py`/`bs24.py` search back groupings; `greedy3.py` moves one triangle or block at a time, checking each with lmpack.
- `a9/`: `fsim.py` is a whole packer in Python over per-material front orders and back lists (matches lmpack on volumes 2-4 in about 0.3 s); `rseq.py`/`rorder.py` recover retail's chart order by replaying the skyline packer; `search3.py`/`search4.py`/`greedy.py` search orders and backs together (fronts and backs have to move together to rebuild retail's charts); `writer.py` writes the lines; `est2.py` is a stricter estimate (a triangle that leaves its place never counts as better).

Result: volume 2 materials 23-27 and volume 3 materials 43-45 reordered, 3791 -> 3879 of 4398 at retail's texels, lightmap score 2.872 -> 2.834 (data commit 370d2a2). Paths inside are the cloud machine's. Bake every candidate: the estimates rank, they don't predict.

## Later passes (Dec 20)
- `a12/` (with the tools of agents 10 and 11 in `a12/tools/`): `fsim2.py` is the Python packer over front orders, backs and front corner turns (`#! apetris -turn`/`-flip`, numbering in `premap.json`); `init3.py`/`rchart.py`/`rseq.py` read retail's chart order; `gmat.py`, `greedy6.py`/`greedy7.py` and `anneal.py` search one or several materials together (materials that share corners across volumes have to move together); `outG.py`/`border.py`/`fast2.py` split a material into groups that share no edges and search each exhaustively, then the back order; `writer2.py` writes the lines; `est3.py` is the estimate rebuilt on a real bake.
- Result: volume 2 material 25 order and volume 3 material 44 backs rebuilt from retail's chart order: 4024 -> 4393 of 4398 at retail's texels, we06 2.812 -> 2.719 (data commit ab54b90). Front corner turns turned out not to change chart links except which edge a front's own back takes.

## we05 (Dec 22)
- `we05/`: the we06 tools adapted to we05 (per-volume texel sizes and pages), plus `local.py` (fast evaluator for a group of materials, cross-volume pairs included), `pairs`/`bperm2`/`mv2`/`mvF`/`mvfb`/`autofix` searches, `w05.py` writer and `rseqf.py` (faster retail chart-order replay). See `we05/NOTES.md`.
- Finding: retail's joined back charts can't form when the backs follow the front order (the shared back hits the 3-link limit), so they need their own `#! backs` order, then whole back charts moved until the chart sequence matches retail's.
- Result: all 6691 of 6691 triangles at retail's texels (was 3860), we05 2.337 -> 1.835 (data commit 6b46249).

## we08 (Dec 23)
- `we08/`: the tools adapted to we08 (no two-sided materials; order lines only), plus `rseqc.py` (retail order replay that picks each chart's starting triangle), `relocate.py`, `marg.py` (keeps volume 1 from fitting one lumel size smaller than retail, which would move every map-0 triangle) and `w08.py` writer. See `we08/NOTES.md`.
- Result: all 7856 of 7856 triangles at retail's texels (was 5416), we08 2.585 -> 2.376 (data commit 354bea7).
- we07 (agentC, Dec 22-23): gs3/gs4/gs5 searches on volumes 1-6 with a Python copy of lmpack (s7.py, fast7.py). Result: 8008 of 12025 triangles at retail's texels (was 6339), we07 2.279 -> 2.232 by triangle, all texels 2.429 -> 2.369, vertex-lit unchanged (data commit c8c78d7). Graded on all four measures and baked twice.
- we04 (agentE, Dec 22-23): order, backs and corner-order lines only (cand2). 17162 of 17634 at retail's texels (was 15260), we04 1.704 -> 1.596 by triangle, all texels 1.301 -> 1.239 (data 7bbe04f). The notes also describe "#! nofold" / "#! orderwind" lines (cand1, 17396): not used, they need the user's approval.
- we01 (agentD, Dec 22-23): 7610 of 8470 at retail's texels (was 6971), we01 3.828 -> 3.816, all texels 3.542 -> 3.525 (data 7bfb83f).
- we02 (agentF, Dec 23): volumes 2, 3, 4, 6 and 12 completed (cand1, whole volumes only, none lost): 8861 of 15437 at retail's texels (was 7730), we02 3.909 -> 3.901 by triangle, all texels 3.205 -> 3.182 (data 518af63). Partial-volume candidates (9148, 9311) baked 3.903 and 3.907: worse by triangle than whole volumes only. Vol 1 (866/5038) blocked at chart 47 by the 3-link limit.
- we02 vol 1 (agentL, Dec 23): retail's chart order recovered past chart 47 (its big chart comes first, seeded at 4:130). Charts 0-342 at retail's texels: 9651 of 15437 (was 8861), 2.880 -> 2.866, all texels 2.522 -> 2.494 (data b1e3ec9). The longer partial page (2074 in vol 1) was a trade (texels better, by triangle 0.0008 worse).
