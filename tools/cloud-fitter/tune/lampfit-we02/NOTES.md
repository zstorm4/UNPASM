# lampH notes: we02multi02 maps 12 and 15 lighting (Dec 23)

## Where the error is
- score.py on r40-b: map 15 (294 tris, 11.9, 18% of sq error), map 12 (1509 tris, 4.87, 15.6%). Binning by position: the map 12 and 15 error sits at the
  two ends of the tunnel (vol15): the WEST doorway (x -171.2..-169.99, plus the room-side frame in vol12 at x -172..-177 and the ceiling above it at y ~30.9)
  and the EAST doorway (x -122.82..-119.2).
- Each doorway is an arch whose inner surface is a light fixture: `apeinfo -tris vol15 4` = tecc_lgt1, 40 triangles, on the arch's inner faces
  (west: z -18.6..-15.7 and -8.7..-5.8, y 1.7..10.2; east: y -3.4..5.1). NB: the normals in the .lmv / score.py are the negated source normals
  (e.g. tri 14933 n (0, 0.13, -0.99) in score.py, (0, 0.09, 0.996) in the source): the "-z" fixture faces face into the opening.
- Our lamps at the west doorway are a cluster of small fitted point lamps sitting on the fixture faces: lmfit025 r 14.6 at 0.1 from the -z fixture face,
  lmfit117 r 4.3 just in front of the tunnel-side face, lmfit060 r 5.8, green on the tunnel side; lmfit113/lmfit119 purple on the room side;
  lmslot09/lmslot10/dslot09b at near-zero strength. This gives hot spots with both signs on neighbouring faces: ours too bright on the fixture faces
  (+30..+48) and the room-side frame (map 12, +20..+40), too dark on the up-facing lower arch faces (15023/15024, -39) and the ceiling over the door
  (12831, 12864, 13606, -30). The east doorway has the same layout (lmring01/02 + lmshoot/lmshoot5 green on the tunnel side, dslot06/lmfit102/lmslot06
  purple on the room side).

## Cause (as far as found)
- West: the lamp balance at the doorway is wrong, not a missing blocker or placement: the simulator reproduces pasm there (triangle by triangle within
  a few levels, e.g. 14933 sim 127/131/151 vs pasm 128/133/156), and a local least-squares fit of the existing lamps against retail consistently asks for
  softer light: larger radii and lower strengths (lmfit119, lmvtx01/01m, lmfit153 radius +16-45%), the hot lamps lmfit117 -42% and lmfit119 -34%,
  lmfit025 moved off the fixture face, lmslot10 and lmfit130 to ~0. That matches the PROMPT's warning: small fitted hot spots stand in for a few
  softer real lights at the fixtures. Replacing the whole cluster by a pair of larger-radius fixture lights per side was NOT tried (time).
- East: not fixable with the simulator as it is. On the east arch the simulator disagrees with pasm (map 15 sim-vs-pasm RMS 20-30 while every other map
  is 3-6): tri 14845 (x -119.2, faces the east room) pasm 130/153/126 (green, retail 168/191/168) but sim 34/29/43 - the sim blocks lmring02/lmshoot
  by vol15:003 tecf_met03 (`-why`) while pasm lets them through. The slanted floor faces at y ~-5.2 along the tunnel are the other way (sim 40-55,
  pasm 16-24 = retail). The east doorway error in pasm (14845/14846 too dark, 14816/14910/14819 too bright) therefore can't be fitted with sim deltas;
  an east fit that the sim liked made vertex samples worse (2.82 -> 3.00) and map 1 worse, so it was dropped. Next step there: find what the sim does
  differently from pasm on those arch faces (normal/side test or the blocker rule for vol15:003), before touching the east lamps.

## Tool findings (worth keeping)
- lmbake's default `-samples 300000` does NOT cover every texel with PASMRASTER=1 on we02: there are 791,729 texels + 3,336 vertex samples. With the
  default, map 15 had 2,057 of its 5,534 texels and pasm's grow filled the rest from neighbours, so sim-vs-pasm looked far worse than it is.
  Use `-samples 1000000` for we02 (1M run: ~10 min with all 193 lights; ~1-3 min for a lights file of 10-70 lamps).
- lmbake's "against retail" lines and `-vertdump`'s rR/rG/rB are the master you pass in (here our r40-b bake), not retail. For retail vertex colours run
  lmbake on retailxbox.mst with a lights file holding no lamps and `-vertsamples 1 -vertdump` (same 3336 samples, matched by position + normal).
- ldump `(vertex)` lines carry per-light contributions for the vertex samples (in vertdump order), so the vertex-lit effect of a lamp change can be
  predicted linearly too.
- Sim vs pasm after the full-texel run (pipe.py post-process): maps 2-7, 11-14 RMS ~3-6 (sim ~2-3 levels brighter on average), map 15 RMS 20-30.

## Method / scripts (scripts/)
- tridump.py, view.py: per-triangle retail/ours colours and PIL drawings of the doorway (v_top.png, v_zy.png, ro_zy.png); m15_sim_pasm_ret.png.
- simlib.py: ldump loader (cached .npz), map rebuild, pasm post-process (pipe.py), Scorer (score.py's 4 points per triangle on our layout).
- pert.py: a lights file of only the named lamps plus copies moved +min(0.4, 0.1 r) in x/y/z and radius x1.1.
- fit.py: linearised bounded least squares (scipy lsq_linear) on per-lamp channel scales (-0.9..+1.5), moves (+-1.5 steps) and radius (+-20%),
  objective = by-triangle squared error (pasm DXT + predicted change through grow/blur) + 3 x vertex-sample squared error + ridge 50.
  CUR=<ld> re-linearises around an earlier step.
- apply.py: writes the solution into a data file (lamp lines only; colours renormalised to max 1, strength takes the scale).
- sub.sh: simulated bake of only the named lamps of a data file (1M samples, -ldump, -vertsamples 1).
- verify.py: replaces the named lamps' contributions in base1m.ld by the new ones, post-processes, and predicts pasm's by-triangle score
  (pasm r40-b + sim delta), texel RMS on at-place maps, and vertex-sample mean |diff| against retail.
- Runs: fitW_v3 (round 1, -> it1/W_v3: 3.821), it1/fitW2 (round 2 -> it1/W2 = cand1: 3.785), it1/fitW3 (round 3 -> it1/W3 = cand4: 3.780, map 14 worse),
  fitW_k (strength/colour only -> cand3: 3.864), it1/W2near (cand1's 9 doorway lamps only = cand2: 3.814), fitE_v3 (east, dropped: 3.887, vertex worse).
- Linear predictions over-promise on map 12 (round 1: linear 4.01, sim 4.72); position/radius steps were therefore limited to 1.0 step in later rounds.
