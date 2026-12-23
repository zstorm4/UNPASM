# agentM (we02multi02 placement search, vol 1 then 8/9/10): method, tools, findings (Dec 23)

Start: agentL's work copied in (tools/, runs/, base/ = agentL's base build used by the simulator as "committed").
agentL's notes are in NOTES_agentL.md / STATUS_agentL.md. agentL's cand2 is kept as agentL_cand2/ (not mine).
now/ = build of the current data file (/home/user/src/data/Worlds/we02multi02.txt = agentL cand1): 9651, vol 1 1656.

## Result
Vol 1 is complete: 5038/5038 at retail's texels (lmpack -check, lmtools-main), every chart matching retail
(see STATUS.md). No "#! nofold" or "#! orderwind" was needed; two "#! backs" lines and two "#! apetris -turn" lines were.

## How vol 1 got done
1. Material 14 (lmpack numbering), the twin trap. The 48 pairs of geometric twins in material 14 wind the same way
   (same normal, only the first corner differs), so "#! orderwind" (which picks twins by winding) and "#! nofold"
   (which only unfolds two-sided materials) cannot touch them: the build always gives the earlier place to the
   lower-numbered copy (canon.py), and only the order can change. A hill climb on the order of 23 labels
   (104-111, 447-454, 259, 260, 136, 137, 149, 150; my/sa.py, strict duplicate accounting DUPSTRICT=1) found an
   order in ~250 tries that gives retail's grouping exactly:
   - chart {110,111,136-159 + 453,454 + the twins 441,442,469-474} (75x72 at 0,296),
   - chart {104, 105-109 + 447,449-452, 110, 111} (546,289): one copy of 104, 110 and 111 each,
   - chart {259, 260, 448} (75,292): the other copy of 104 (retail really puts it there: its master texels
     are at (94,293), next to 260),
   plus agentL's x9a move (14:354 as the seed of the 337-360 chart). runs/m14done.pkl. Material 14 complete.
2. Materials 15-35 (charts 364-1037): agentL's frontier search (tools/cons5.py, KEEP=1, DUPSTRICT=1) plus
   - BOXCHK=1 BOXDUP=1 (a chart only counts if its box is retail's; charts holding a twin skip that test), and
   - EXACT=1 EXACTFROM=363 (my addition to tools/eng.py: from chart 363 on, a chart only counts if it is a union of
     whole retail groups; without it charts missing a member whose box did not change were accepted, e.g.
     16:230-235 without 232/233 and the 16:371 chart without 17:300).
   - my/linkfix.py when cons5 sticks: at the first chart off, for the retail group it should be (most overlap, or
     each group the skyline puts at its retail spot with a seed that passes the normal test against all members),
     tries order moves that cut a link to an extra member (typically a third triangle on the same edge, e.g. move
     17:301 after 17:1312 so 17:1125's slot ends on 17:301) or add a link to a missing one (seed choice by normal
     test: 16:230-235 needs seed 230/231/234; 16:220-223+17:64-79 needs seed 220 or 223).
   - my/autoperm.py / my/perm.py: every order of a small block at the frontier (17:1451,1452,1415,1448-1450).
   - by hand: 17:1497 / 17:1499 / 17:1501+1683 charts before the 17:1546 chart (the 1501 chart must be built before
     the chart that roofs over its spot); 17:301 right after 17:300 (keeps 17:300 in the 16:371 chart).
   - my/drive.sh / my/drivev.sh alternate cons5 -> linkfix -> autoperm until stalled.
3. Two-sided materials 36 and 42 (lmpack numbering). Retail packs the backs of 36:12-17 first and the backs of all
   six faces of 42 first. Turns ("#! apetris -turn vol01 34 12,13,14,15,16,17" and "... 40 0,1,2,3,4,5", writer
   numbering) with front order 0,9,1-8,10,11,12,15,13,14,16,17 (my/perm36.py) gave the front section; the back
   section needed an explicit back order, written as "#! backs vol01 36 ..." and "#! backs vol01 42 1,0,2,3,4,5"
   (cons5 found both). The "#! backs" material number is lmpack's (36, 42); the build accepts it ("backs: 24 back
   faces written out in 2 materials") and lmpack -check confirms every triangle. "#! nofold"/"#! orderwind" were
   not needed.

## Caveats
- "#! backs" makes materials 36 and 42 one-sided with explicit back triangles (that is how the build writes backs,
  Recovery/LightData.WriteBacks). The triangles are the same ones pasm makes when it doubles a two-sided material,
  but the material is no longer flagged two-sided in the source pasm reads. Bake to see whether pasm lights them
  the same (Decompile.cs notes pasm lights explicit backs of vertex-lit materials brighter; these two are
  lightmapped).
- The material-14 twin copies are grouped as retail groups them (one copy of 104/110/111 in each of two charts),
  checked with strict duplicate accounting.
- tools/w08.py patched: a "#! backs" line goes after the last "#! sha256"/"#! apetris"/"#! backs" line when the
  data file has no "#! turnfold" line (we02 has none).

## Vols 8, 9, 10
- Vol 8: material 0 has 6 twin pairs that retail splits across charts ({45,47} and {129,131} side by side); a hill climb
  on material 0's order (my/sa.py VOL=8 MAT=0, focus 45-55,128-133,66-68) went from chart 13 to 52, the driver then to
  77, and a hill climb on material 4 (focus 0-15,39,90-105) to 79: 338/1023, nothing lost (cand2).
- Vol 9: stops at chart 262 (the 70-triangle 2:0 chart is seeded before the 2:18-29 groups retail builds first; moving
  those first puts the 2:0 chart at its spot but 2 lumels too wide). Without the keep guard 1530 but 190 base
  placements lost: rejected.
- Vol 10: material 4 twins (1/10, 2/7, 3-9/40-45); hill climb reached 316 but lost 3: rejected.

## Files
- my/: ev.py (charts / pack check helpers), mv.py, mvm.py (order moves), nb.py (edge neighbours and link slots),
  why.py (why a triangle is not in a chart), seeds.py (valid seeds by normal test), sa.py (hill climb), linkfix.py,
  autoperm.py, perm.py, perm36.py, insert.py, lostk.py, drive.sh, drivev.sh.
- runs/: m14done.pkl (material 14), d6_c1.pkl (vol 1 complete; cumulative over all changes).
