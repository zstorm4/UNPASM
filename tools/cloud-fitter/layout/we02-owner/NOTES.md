# map1P: why we02multi02's map 1 is wrong in pasm r54-b (Dec 24, 01:25-02:15 UTC)

Inputs: data file /home/user/src/data/Worlds/we02multi02.txt (read only), pasm's bake r54-b, source r54/b/out/we02multi02.wld,
pasm source (read only). Nothing baked, committed, pushed or installed; pasm/Wine untouched. Everything is in this folder.

## Task 1: tri 1769 (6.5% of the level's squared error) - cause: which triangle owns the shared texels (triangle order)

**Mechanism in pasm** (Radiosity.cpp):
- `Rasterize` (3682-3993) walks a triangle's edges conservatively: every texel an edge or row of it touches, sampled at the texel
  centre extrapolated on the triangle's own plane.
- `EmitPointLight` (748-870) and `TriNrml` (1383-1412) only act where `*pMask == 0`, then set it to 1. So in each pass the FIRST
  triangle in `m_TriangleList` (the source order) that touches a texel owns it: its plane gives the position, and the element normal
  is that triangle's vertex normals interpolated with clamped barycentrics (Rasterize with m_bInterpNrml, 3930-3960).
- Then `RenderLMapTexel`, `GrowData(9)` into zero texels, `BlurFilter(9)` over non-zero ones, floor (LightMapTex.cpp 1337-1350).

**Tri 1769 and 1768** are two slivers of vol01 material 37 (tecf_trm03, source mtl 39), 20 units long, sharing texel row 532
(cols 607-630). Their vertex normals (compiled, identical in retail and ours):
- 1769 (compiled 1.37.0.14): (33.46,18.873,-7.652) n(-0.011,0.879,-0.476); **(34.154,19.018,-7.397) n(0.027,0.263,0.964)**;
  (13.97,19.072,-6.853) n(0.013,0.880,0.476).
- 1768 (compiled 1.37.0.15): (13.97,18.359,-7.882) n(-0.015,0.822,-0.569); (33.46,...) n(-0.011,0.879,-0.476); (13.97,19.072,...) n(0.013,0.880,0.476).
1769's corner at x=34.154 has a normal turned to +z. In r54 the source order (source mtl 39) is 1769 (index 5) before 1768
(index 6), from `#! order ... 1.37.0.14+2 ...`. So 1769 owns row 532, its interpolated normal swings toward +z along the row, and
lmfit011 (32.2,32.3,-12.0, the only lamp there) falls behind it.

**Evidence**
- r54-b texels (map 1, cols 616-631): row 532 R = 44 55 66 66 57 57 57 49 49 49 49 49 41 32 24 16; retail = 44 55 66 66 74 79 84 90
  99 101 104 107 107 107 87 49. Rows 533-535 are GrowData copies of row 532 in both (retail bright, ours dark); rows 528-531 match.
- Simulator (PASMRASTER=1, -bounce, r54-b, s/base.ld): lmfit011 on row 531 (owner 1768) rises 49 -> 97 to the right, on row 532
  (owner 1769) it falls 52 -> 0 by col 626. My pasm post-process emulation of the sim's raw texels (s/post.py) reproduces pasm's
  window to RMS 3.6 (row 531 74-flat and row 532 57 -> 41 included).
- Unshadowed model (s/own.py: position on each plane, pasm's clamped-barycentric normal, lamp formula of LmScene.Direct) for
  lmfit011 on row 532: under 1769 52 48 42 33 22 16 12 9 6 4 2 0 (matches the sim), under 1768 57 62 67 73 78 83 88 93 96 100 102 103:
  retail's shape and level. So in retail's source 1768 came before 1769.
- `-why 24 18.97 -7.5`: lmfit011 reaches the texel (no blocker), so it is not a shadow, clear/nolmblock, or a missing light.
- lmpack -check with the two swapped: vol 01 still 5038/5038 at retail's texels (the chart layout doesn't depend on this order).
- Not the sliver's width itself: pasm samples it fine; it is which neighbour's normals fill the shared row.

## The same mechanism elsewhere in map 1 (Task 2, part 1)
s/shared.py lists every map-1 texel two or more triangles rasterize, models each candidate owner (no shadows) and compares
with retail and pasm. Pairs where retail looks like one owner and pasm like the other (gain = summed |retail - prediction|):
- 1768/1769 (3234). 
- **The rail end caps, vol01 material 17 (tecf_wall01, source mtl 19)**: each cap face has one corner normal turned up
  ((0.45,0.87,-0.18) etc.):
  - east, z=-8.53 face: 2286 (1.17.1.15, normals up) owns before 2285 (1.17.1.16) -> ours +25/+42/+41 too bright; retail matches
    2285 (e.g. texel (494,489): retail 41/65/74, model 2285 42/62/67, ours 85/137/145). Gain 1044 (+94 with 2287 1.17.1.14).
  - west, z=-8.0 face: 2298 (1.17.1.21) owns before 2300 (1.17.1.23) -> 2300 +26/+42/+45; retail matches 2300. Gain 852+444.
  - east, z=-16 face: 2530 (1.17.0.36) owns before 2529 (1.17.0.37) -> 2530 -18/-29/-29; retail matches 2529. Gain 497+165.
  These are score.py's 2285 (+31, 1.4%), 2300 (+31, 1.6%), 2530 (-24, 0.8%): the "lmfit011 z balance" look of clusters B/D was
  this, not the lamp.
- Shadow variant (s/shadowdet.py: owner's sample sits below a neighbour, sim raw 0, another owner would be lit): rail sliver row 3
  cols 326-337, owner 3395 (1.0.0.31, source mtl 2 index 42) is extrapolated 0.17 under the surface ((-100,18.648,-15.2) vs
  18.819) and blocked; retail matches 3339 (1.0.0.48, index 44) closely (retail 99 99 82 82 73 65 66 60 54 49 41 38 35, model 3339
  101 94 87 80 73 67 61 56 52 47 43 40 37). The sim's row 4 (owned by 3339) is lit at those values.
- Not used: 3350/3352 (3393 at index 9 owns those texels first; the swap would do nothing), 3352/3393, 4044-4047, 2533/2534 and
  the rest (each under ~0.1% and/or ambiguous). Maps 2-15: only small pairs (map 12 13490/13491, map 5 7756/7758).

## Task 2, part 2: what drives the rest of map 1 (after the order fixes, cand3 forecast: map 1 43.7% of the squared error)
16-unit cells of score.py's r54-b csv (s/r54.csv), lights from s/base.ld:
1. **Pad-0 structure** (x -25..-44, z 34-58; tris 1383/1421/1345 -15..-18, 1378 +15, 1381 -12/-14/-31, 1163 -20/-24/-43; ~12% of
   the level's error before the fixes). Lights: lmfit161/lmfit162 (frozen, pad 0) and lmfit125. Retail has extra bluish light:
   - 1381 (z=53.66 face): pasm and sim at the floor (16); `-why`: lmfit125 would add 41/43/64 but is **blocked by vol01:018
     tecf_shal01**, lmfit004 5/9/26 blocked by vol01:024 tecf_met03. Retail ~28/30/47 = lmfit125's colour x0.7. Either tecf_shal01
     did not block there in the original (a #! clear/noblock question: outside this task's line kinds) or a light on that side is
     missing.
   - 1163 (x=-43.66 wall): lmfit125 reaches it (53/57/84); ours too dark in lmfit125's colour proportions. lmfit125 x1.1, x0.9 and
     blue x1.15 all forecast worse overall (2.538/2.546/2.536 vs 2.509): lmfit125 is at its optimum for everything else it lights,
     so a second bluish source is the likelier cause.
   - 1383/1378/1345 are lit by the frozen pad lamps (mixed signs): left alone.
2. **Fixture stand-in lamps.** lmfit011 (east) and lmfit008/lmfit156 (west) sit against small hot strips (map 1 texels
   (476,488-501), (603,488-501): x 35 face, y 29.4-30.2; retail is saturated there too, so the fixture is real). Their direct light on
   the strip is 800-3000 raw. A 1-unit z move of lmfit011 forecasts 2.98-3.94 (from 2.56), strength or radius +-8% +0.07: the strip's
   saturation edge moves. The west tops 2244/2245 (-18..-22) and 1813 (+18) get only lmfit156, 0.8 above / 1.1 below their planes
   (grazing, creased normals). A point lamp can't fit both; per the PROMPT these small hot lamps stand in for the fixtures (an
   emissive strip or two softer lights) - not tried here.
3. Lamps in general: lampN's per-lamp optimum holds (every lamp change I forecast was worse). The remaining sign-mixed residue
   is shape (fixtures, smoothed creased normals, shadow edges), not level.
4. Smaller: 1870/1871 (x -36.3, z -78..-54; lmfit045; blue -11/-12), 3086/3087 (lmfit044, +10..+18), remaining rail slivers
   3336/3395/1764 (rms 10-15 after cand3).

## Simulator
The sim already reproduces pasm here (its PASMRASTER owner is the first triangle in the MASTER's compiled order, which agreed with
pasm's source order for these triangles). It cannot forecast an order change. Exact fix (not made): in LmScene.Build's PASMRASTER
path, when `-source` is given, visit triangles in the source .wld's order (pasm's m_TriangleList: per segment, per material, the
source triangle order; match each compiled triangle to its source triangle by corners, as triat does) so `Done` gives ownership as
pasm does; the same order should feed LmBvh.PasmEdges (edge links also follow list order). Useful too: `-why` could print a
texel's owner and the other triangles touching it.

## Forecast method (s/lampfc.py)
pasm r54-b .lmv + post(cand raw) - post(base raw), post = pipe.py grow 9 + blur + floor 16, base raw = sim ldump (r54-b, -bounce).
For an order change the texels whose first toucher changes get model(new owner) - model(old owner) added (grpv: the old owner's
shadowing removed first, f = sim raw / model). Lamp variants: one-lamp runs (s/one.sh, 6 s) replace that lamp's direct light.
Checked: no-op replacement gives 2.5601 again; the window emulation and full-map post agree (2.5601 / 2.3443).
"All texels" is lampN's texpts.npz proxy (2.3565 on r54-b vs the grader's 2.367).

## Risks
- Edge links (BuildConnectivityData) follow the triangle list order too; where a third triangle shares an edge with a swapped pair,
  the surviving link and so a near-edge shadow can change. Not simulated.
- cand3's gain assumes 3339's sample at row 3 is unshadowed (it lies on the 3336/3339 edge); the sim's row 4 (3339) supports it.
- Row 531 cols 630-632 (1768/1769, both dark in sim and pasm, retail 74/121/132): forecast as unchanged; possible upside.

## Files
s/ holds the scripts (small). The big intermediates were deleted: to rerun, regenerate s/base.ld with
`PASMRASTER=1 UNPASM_LOCAL=/home/user/pasm/PasmFolders/Local lmtools-main lmbake r54-b/mettlearms_xb.mst we02multi02 s/cur.lights
-source r54/b/out/we02multi02.wld -samples 1000000 -vertsamples 1 -bounce -shooters -ldump s/base.ld -ldumponly` (~2 min),
s/ndall.txt with `lmtools-main normdump r54-b/mettlearms_xb.mst we02multi02 0 0 0 5000 > s/ndall.txt`, then `python3 s/shared.py`
(writes s/shared.pkl) before s/pairs.py, s/shadowdet.py, s/lampfc.py (e.g. `python3 s/lampfc.py tag grp=1769,1768>1768,1769`).
