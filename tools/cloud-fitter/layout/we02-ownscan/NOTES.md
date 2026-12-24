# ownQ: source-order texel ownership in the simulator, and an order scan of we02 (Dec 24, 03:05-04:10 UTC)

Inputs (all read only): data file /home/user/src/data/Worlds/we02multi02.txt (= r56/d/store), pasm bakes r56-d and r54-b,
sources r56/d/out and r54/b/out, retail master (ids and corners only, read in place; nothing from it kept), pasm source.
Nothing baked, committed, pushed or installed; pasm/Wine untouched; nothing written outside this folder.

## Task 1: simulator fix (simorder.diff, against /home/user/src/push/UNPASM-main; applies cleanly with patch -p1)

pasm's m_TriangleList is filled by CLightMapGen::AddVolumeKongMesh volume by volume, each volume's Kong mesh by segment,
material and triangle (LightMapGen.cpp 286-600, AddTriangle). Rasterize walks that list, TriNrml / EmitPointLight act only
where *pMask == 0, so the first triangle in that order owns a shared texel; BuildConnectivityData links edges in the same order.

Change (src/lmtools/LightModel.cs, LightBake.cs):
- `LmSourceOrder` (new class): every source triangle's global index (segment, material, triangle). A compiled triangle is found
  by its corners (0.01 grid; among equal corner sets the same texture, then the nearest vertex normals, each source triangle used
  once), else as the source triangle its centre lies in (a piece clipped at a volume boundary), else it keeps the index of the
  compiled triangle before it. On we02: 15429 lightmapped triangles by corners, 6 inside, 0 missed; casters 18193 / 6 / 0.
- `LmScene.Build` (PASMRASTER path, when `LmScene.OrderSource` is set): each volume's lightmapped triangles are collected and
  rasterized in source-index order (ties: compiled order), so the shared `Done` set gives pasm's owner.
- `LmBvh.PasmEdges( long[] Order )`: the same edge-link loop, visiting triangles in the given list order (volumes by source
  index, placed objects after, as pasm adds them); null keeps the old index order.
- `lmbake`: with `-source <wld>` and PASMRASTER=1 the source also sets the order (log line "texels in the source's triangle
  order: ..."). Test flags: `-masterorder` (old behaviour), `-masteredges` (texels in source order, edges in master order),
  `-orderdump <file>` (each lightmapped triangle in visit order: lightmap, source index, corners).
Build: build/lmtools.csproj (net8.0, src = ownQ/src); binary build/bin/Release/net8.0/lmtools.

### Verification (PASMRASTER=1, -bounce, -samples 1000000, -vertsamples 1, UNPASM_LOCAL=.../PasmFolders/Local, lights
map1P/s/cur.lights = the data file's lamps; sim post-processed with pipe.py grow 9 + blur + floor 16, compared with pasm's own
.lmv of the same bake; s/cmp.py)

Sim vs pasm, by triangle (score.py's 4 points): r56-d 4.338 (master order) -> 4.156 (source order); r54-b 4.299 -> 4.155.
Per map (RMS over the sim's texels, mean of R/G/B), r56-d, master order -> source order (r54-b gives the same table):

| map | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| master | 0.022 | 3.612 | 1.687 | 1.779 | 2.171 | 2.140 | 1.407 | 0.224 | 5.425 | 4.118 | 5.552 | 2.085 | 4.395 | 4.130 | 2.647 | 6.060 |
| source | 0.022 | 3.490 | 1.662 | 1.782 | 2.171 | 2.140 | 1.407 | 0.224 | 5.381 | 3.918 | 5.368 | 2.071 | 4.335 | 4.101 | 2.391 | 6.048 |

13 maps better or equal; map 3 +0.004 and map 7 +0.0003 (noise level; no map gets worse beyond that).
Swapped triangles, sim vs pasm rms (master order -> source order):
- r56-d (the swapped source): 2300 39.1 -> 2.8, 3336 26.1 -> 2.8, 3337 27.1 -> 3.3, 3339 21.2 -> 1.8, 3395 28.0 -> 4.8,
  3396 26.5 -> 5.5, 1764 22.8 -> 9.3; 1768 1.2, 1769 1.5, 2285 7.3 -> 7.2, 2530 2.6 (already right: there the compiled order
  follows the source).
- r54-b (pre-swap): unchanged and already close (1769 2.7, 1768 4.5, 2285 2.2, 2300 5.0, 2530 1.6, 3337 1.1, 3339 1.6):
  r54-b's compiled order agreed with its source there, as map1P found.
- Texels whose owner differs between the two orders (r56-d, s/pairvote.py): 4148 owner pairs, pasm agrees with the source order
  in 122 by more than 3 levels a texel, with the master order in 7 (all small); summed |sim - pasm| 171647 -> 154216.
- Edge links: with `-masteredges` sim vs pasm is 4.224 (source edges 4.156); tris 10254/10255/14352/14353/14382 differ by
  22-60 levels. So pasm's edge links follow the source order too (confirmed, not just a risk).
- Left over (not ownership): 2286/2287/2298/2529 are 10-14 off pasm in either order (the saturated fixture strip near lmfit011;
  intensity/clipping, not order).

## Task 2: order scan (s/scan.py, s/fc.py, s/single.py, s/greedy.py, s/edit.py)

Scan build (src_scan, build_scan; NOT part of simorder.diff): env OWNQ_ALL=1 samples every texel for every triangle that
rasterizes it (ldump token "T<visit index>f|n": first owner or not), so each possible owner's raw light, shadows and the bounce
included, comes from the simulator itself; `ownqids <mst> <world>` lists compiled ids (v.m.c.t) with corners.
- r56-d: 788785 texels, 171978 shared by two or more triangles (all maps). Candidate move = "B's id just before A's id" in the
  "#! order" sequence, A the current owner, B another toucher in the same retail volume.material (so the same source material;
  checked afterwards: the volume.material sequence position by position is unchanged, i.e. tokens only reordered within a material).
- Ranking: summed |texel - retail| change where B would take over (at-place triangles), then the top 300 (round 2: 400) forecast
  singly (fc.py: pasm .lmv + post(new raw) - post(base raw), by triangle and the texpts all-texels proxy), then greedy combination.
- Round 1 (base r56-d): 37 moves accepted; one (2.14.0.2 before 2.14.0.0) moves a vol 2 chart (lmpack 13216) and was dropped:
  36 moves. Round 2: rescan of cand2's built source, 18 more (by-triangle or all-texels gains, neither worse).
- Each candidate was then built (brief's build) and run through the fixed simulator from its own source (texel owners AND edge
  links in the new order): the full-sim forecasts equal the owner-only forecasts to 4 decimals, so no edge link changed with these
  moves (within the simulator). -orderdump of cand2 confirms all 36 moved triangles now come before their partners.
- The sim agrees with pasm at the triangles these moves change (median 2.7 levels rms before the move), so the forecasts rest on
  texels the simulator already reproduces.

Biggest finds: tri 2244/2245 (vol 1 tecf_wall01 west tops, 1.17.1.57 before 1.17.1.56: 38.4 -> 11.7 and 27.0 -> 3.8; map1P had
put these down to lmfit156 grazing), 12831/12864/12855 (12.19.0.15 before .14), 14610/14613 (14.2.1.8 before 14.2.1.6),
14358-14360 (13.4.0.14 before 13.4.0.12), 1870/1871 (1.29.1.35 before .34), 3350-3352 (1.0.0.55 before 1.0.0.33),
14730/14731, 1813/1840, and the 3336/3395 rail slivers again (1.0.0.50 before 1.0.0.30, then 1.0.0.48 before 1.0.0.50).

## Risks
- Forecasts are the simulator's: where it is off pasm (DXT, saturated strips, bounce), the gain can differ; the changed triangles
  were checked to be ones it reproduces. Small triangles (12831/12855/12864: 3 texels) carry a large by-triangle weight.
- Edge links follow order (confirmed above). The candidates' full sims include it and show no change, but pasm's Kong mesh
  could differ from the source in ways the sim doesn't see (clipped pieces: 6 triangles found only by containment).
- One move worsens a triangle a lot: 1.22.1.6 before 1.22.1.4 (round 2, cand3 only): 1323 3.9 -> 14.1 for 1307 21.8 -> 13.4.

## Files
simorder.diff; src/ (fixed copy), build/ (its csproj and binary); src_scan/, build_scan/ (scan build); run.sh (sim run),
bld.sh (build + lmpack -check); s/ (cmp.py verification, pairvote.py, own.py, win.py, scan.py, fc.py, fcsim.py, single.py,
greedy.py, edit.py); ld/ (logs, move lists greedy.pkl / moves36.pkl / greedy2.pkl (visit indices of the r56-d / cand2 scans),
candidate forecast pickles); candN/. The big ldumps, scans and visit-order dumps were deleted: rerun run.sh (and the OWNQ_ALL
scan with -orderdump) to regenerate (~1 min each).
