# eastI: why the simulator and pasm disagree on we02multi02 map 15 (Dec 23)

Inputs: data file /home/user/src/data/Worlds/we02multi02.txt (read only), pasm's bake of it r42-b, its source r42/b/out/we02multi02.wld.
Everything here is in /home/user/work/we02/swarm/eastI. Nothing baked, committed or pushed.

## Short answer
It is the simulator (three things), not the data file:

1. **pasm's one indirect shot was left out.** pasm shoots once from the hottest texel of the whole level (Radiosity.cpp DispenseLight /
   EmitHighestEnergy; one iteration at our quality). lmshoot sits 0.35 from the tunnel-side face of the east arch (x -122.82), so that texel
   (-122.82, 1.2, -18.8), radiance 51.5/73.6/44.2 (0-1 units), is the shooter. EmitHighestEnergy multiplies the two cosines and clamps
   the product (F = fA1 x fA2 ..., Radiosity.cpp ~1575-1580), so two faces back to back count: the arch's room-side face (x -119.2, facing +x)
   gets the green shot through the solid arch (no triangle between the two faces). That is all of 14845's green: pasm 130/153/126,
   sim direct only 33/27/42, sim + the shot 130/154/125. lampH's runs used the tune build's `-ldump`, which writes direct light only,
   and lmbake runs the shot only with `-bounce`.
2. **Transparency masks were all solid.** The bake masters (r40-b, r42-b mettlearms_xb.mst) hold only the world and its 16 lightmaps, so
   LmScene's MaskOf found no mask texture (Master.Find(tecf_glas01.tga) fails) and every mask material blocked as solid; and sub.sh ran
   with UNPASM_LOCAL=- as well. pasm reads the mask from its local TGA (LightMapGen.cpp 363-367 SetCurMaterial_ZMask; RayTrace
   Radiosity.cpp 3283-3300 multiplies by 1 - alpha and goes on). /home/user/pasm/PasmFolders/Local/TGA/Levels/Spy Vs. Spy/tecf_glas01.tga
   corner alpha 142: 44% gets through. In we02 that is tecf_glas01 (the glass over the tunnel's floor channels, vol15), tecf_cables,
   tem_net02, tom_jpad00, tewrglass01, tecf_gfx_12, tecf_grph02 (8 masks in all).
3. **The edge-neighbour rule was too wide.** The sim skipped any triangle sharing an edge with the receiver's triangle (_SharesEdge).
   pasm keeps ONE link per edge (LightingSolution.cpp 1765-1815 BuildConnectivityData with EdgeMatch, LightingSolution.h 582-640:
   later matches overwrite the edge's link on both triangles; a triangle stops collecting after 3 matches) and RayTrace
   (Radiosity.cpp 3211-3232) skips a candidate only if one of ITS links is the origin triangle. Where three triangles meet on an edge
   (the glass panel on a floor rib's top edge) the glass still blocks in pasm. Evidence: rib end-face texel (-137.6, -5.2, -6.56):
   sim "reaches it" for lmring01/02, lmfit025, lmfit102; with `-noedgerule` "only 44% of it reaches it, through vol15:013 tecf_glas01";
   sim 49/65/48 vs pasm 22/29/22 (= 0.44 x sim).
   Also: pasm traces the shot from the SHOOTER with the shooter's triangle as origin (EmitHighestEnergy sets m_pOrigTri =
   m_BrightestElem->pTri, RayTrace(shooter, receiver), _bIndirect -> u up to 0.99); the sim traced from the receiver.

Not the cause: *nolmblock / "#! clear" lines (the 5 cleared occluders are elsewhere), one-sided occluders (pasm's direct-light normal test
and the sim's agree: 14845's normal is +x in both), vis-volume membership (pasm traces against every triangle in one kDOP tree).
lampH's "sim blocks lmring02/lmshoot by vol15:003 tecf_met03" is real but beside the point: those lamps are behind 14845 in both.

## Result: simulator vs pasm's own r42-b bake (same lights, scripts/cmp.py, pasm's grow + blur, floor 16)
| | map 15 texel RMS | map 15 by tri | all maps by tri | map 1 | map 8 | map 10 | map 13 |
|---|---|---|---|---|---|---|---|
| sim as it was (direct only, solid masks, any-edge rule) | 24.89 | 16.31 | 4.913 | 4.57 | 5.29 | 7.09 | 5.04 |
| + pasm's shot (`-bounce`) | 7.91 | 8.33 | 4.487 | | | | |
| + masks from the local TGAs | 7.24 | 7.62 | 4.435 | | | | |
| + pasm's edge links, shot traced from the shooter | **6.21** | **4.21** | **4.026** | 3.96 | 4.37 | 4.61 | 4.81 |
No map got worse. Map 15 is now in line with the other maps (2-5). 14845: pasm 130/153/126, sim 130/154/125.

## The fix (C#, scratch copy only): simfix.diff (against /home/user/src/push/UNPASM-main), built to build/bin/lmtools
- LightModel.cs MaskOf: when the master lacks the mask texture, read pasm's local TGA (PasmMaskFile) and use it.
  Run with UNPASM_LOCAL=/home/user/pasm/PasmFolders/Local (not `-`).
- LightModel.cs LmBvh.PasmEdges + _EdgeNeighbour: pasm's one-link-an-edge adjacency (eps 0.01, list order, overwrite, 3-match stop);
  LmScene.Build maps each lightmapped triangle (TriData) to its caster index. `-simpleedges` restores the old rule.
  Caveat: the list order is the master's (volume, material, cluster), pasm's is its Kong meshes'; on 3-way edges the surviving link can differ.
- LightBake.cs Bounce: trace from the shooter (its plane and triangle), u 0.001-0.99.
- LightBake.cs: `-ldump` (from the tune build) now also writes the shot as one more light named "bounce" (index = number of lights),
  `-ldumponly` stops after it. (Two MASKDEBUG=1 diagnostic lines in MaskOf are scratch only; drop them before any push.)
- Always run lmbake with `-bounce` for we02 (the shot is pasm's; it is linear in the lamps that light the shooter texel as long as the
  shooter stays the hottest texel of the level).
Run: scripts/simcand.sh <data file> <out.ld>  (~85 s, all 193 lamps, 1M samples, -vertsamples 1); scripts/cmp.py <ld> (sim vs pasm);
scripts/score_cand.py <base ld> <cand ld> (pasm r42-b + sim delta; by triangle, texels, vertex samples).

## East-arch lamp refit with the fixed simulator
- Strength/colour only (scripts/efit.py, linear, shot scaled by the shooter's radiance): 3.785 -> 3.768 predicted; not worth a bake.
  The arch needs more shot light on its room side (14845/14846/14847 -21..-39) but less direct on its tunnel side (14816/14819/14910 +31..+42).
- lmshoot moved toward the face (more shot radiance, ~1/r^2) and dimmed: try/s1..s3 (x -123.07/-123.10/-123.04, I 0.75/0.80/0.70):
  by triangle 3.736/3.742/3.754, map 15 9.87/9.98/10.21, but vertex samples get further from retail (2.506 -> 2.71/2.64/2.77):
  the vertex-lit trim around lmshoot (vol15:008/009, retail 255/255/242) wants lmshoot strong. These break the vertex rule: not candidates.
- s4..s6 keep the strength and only move lmshoot (see STATUS at the end of this file for their numbers and which became candidates).

## STATUS / candidates (lamp lines only; every other line, the `#! sha256` line and LF endings byte-identical, checked with diff/cmp)
Predictions: pasm r42-b + (fixed sim, all 193 lamps, -bounce) delta, score.py's 4 points per triangle; vertex samples = pasm r42-b vertex
colours (vpasm42.csv, from the r42-b master) + simulated direct change after pasm's colour normalisation (|rgb| > 2 scaled to 2, clamped),
against retail's (lampH vret.npy). The shooter stays lmshoot's texel in all of them.
| cand | change | by triangle | map 15 by tri | map 15 texels | maps 1 / 12 / 14 by tri | vertex samples mean abs diff (all; touched) |
|---|---|---|---|---|---|---|
| base (current file) | - | 3.785 | 10.751 | 13.711 | 4.092 / 4.484 / 4.655 | 2.5058; - |
| cand1 | lmshoot x -123.17 -> -123.11 (0.29 from the arch face instead of 0.35), strength unchanged | **3.743** | 10.020 | 11.994 | 4.089 / 4.473 / 4.646 | 2.5054; 4.269 -> 4.263 (233) |
| cand2 | lmshoot x -123.17 -> -123.13 | 3.751 | 10.156 | 12.236 | (smaller moves than cand1) | 2.5056; 4.385 -> 4.381 (182) |
Why: the shooter texel gets 1.45x / 1.27x the radiance (74.6/106.6/64.0 and 65.4/93.5/56.1 vs 51.5/73.6/44.2), so the single shot lights the
arch's room side (14845 130 -> 158 green, retail 168; 14846 59 -> 80, retail 95) and its inner faces (14924 157 -> 164, retail 182) more,
while the tunnel-side face gets a little less direct (the lamp nearer the plane is more grazing: 14819 150 -> 142, retail 117).
Rejected: s1-s3, s5 (lmshoot dimmed): better by triangle (3.736-3.754) but vertex samples further from retail (vertex-lit trim vol15:008/009).
Risks: the shot is all-or-nothing on which texel is hottest; it stays lmshoot's texel here by a wide margin (lmshoot5's is next).
pasm's vertex pass also shoots (DispenseLight_Vertex), not modelled; the vertex prediction is direct light only.
Bake order: cand1, then cand2.
