# lampR notes: lamp refit of we02multi02 with the source-order simulator, from pasm r58-d (Dec 24, 04:40-06:45 UTC)

Nothing was baked, committed, pushed or installed; pasm and Wine weren't touched; nothing was written outside this folder.
Big intermediates (sim dumps, their .npz caches) were deleted; disk is back to ~12 GB free. Kept: scorer_r58d.pkl (180 MB) and
texpts.npz (53 MB), needed to rerun the proxies. Sims regenerate with scripts/simcand.sh (~75 s for the file, ~5 min for a pert run).

## Setup
scripts/ = lampN's scripts retargeted (lampR paths, r58-d master/.lmv, r58/d source, scorer_r58d.pkl, vpasm58.csv, grade4's
vr_we02multi02_r58-d.csv, lmtools-main = UNPASM e5a122e). New: scripts/rmap.py (per-lamp raw change on given maps, two sims).
- Proxies vs pasm r58-d: by triangle 2.2576 (exact), texel proxy 2.2828 (grader 2.293), vrcolors 1.2873 (exact).
- vpasm58.csv: pasm r58-d's vertex colours (lmbake -vertsamples 1 -vertdump with runs/one.lights, -samples 1000000: with fewer
  samples it only writes one row). Positions match lampH/vpos.npy exactly.
- fittable.txt: lampN's fitlist minus strictfreeze, lmshoot/lmshoot5, lmfit066, and lamps whose radius sphere comes within 4 of a pad
  (141 lamps).

## Rounds (all simulated with the full file)
1. kopt from base with option copies p1a (+-1 step, radius x1.1/0.9), p1b (+-0.5 step, x1.25/0.8), p1c (+-2 steps): o1 =
   2.2400 / 2.2813 / 1.2846 (model 2.2272 / 2.2723). With wtex=1 the model gives texels 2.2665 (not simulated).
2. Option copies around o1, kopt from o1 (wtex=1): o2 = 2.2376 / 2.2730 / 1.2866. Same with wv=2.5: o2v = 2.2416 / 2.2769 / 1.2815.
   Round gain 0.002 by triangle: stalled well under 0.02, so no round 3.
3. Clean-ups by simulated reverts (try/ra..rd, c1m): lmfit155 (grazing, again the only lamp behind map 6 getting worse, as lampN
   found) and lmfit154 (map 5) cost nothing to put back. Map 14 got worse (2.303 -> 2.338) in every fit, even strength-only: it is
   lmfit008/lmfit156/lmfit153/lmvtx05, the lamps on the saturated fixture strips (rmap: 3000-6000 raw units change on map 14 from
   0.5% strength changes). Putting those four back fixes map 14 (2.304) at no cost overall (2.2377).
4. Pad range: kopt only bans lamps within radius+4 of a pad at the start; radius growth let lmfit005/079/084/125 reach into pad 0's
   12-unit zone and lmfit098/lmslot10 come within 12 of pad 1. All six were put back (cost: 2.2377 -> 2.2395, maps 11/13 worse by
   0.015/0.033 because lmfit098 was fitted jointly with lmfit099-101). A kopt rerun with those six banned would likely win part of
   that back (not done: time).

## Findings
- The new simulator agrees with the model less than lampN's did: o1's model forecast was 2.2272 but the sim gave 2.2400; texels
  2.2723 vs 2.2813. Strength-only fits are worse still (s1: model 2.2472/2.2757, sim 2.2536/2.2840): pasm's floor of 16 and the
  saturated fixture strips, which the linear model ignores. So strength-only candidates don't qualify and none is delivered.
- The lamps are close to their optimum on this layout. Biggest residual cells (scripts/kresid.py on base): the pad-0 structure
  (frozen lmfit161/162, ~13% together), map 15 around lmring01/lmshoot5 (+5.6 mean, 2.4%; cand1 improves map 15, cand2 doesn't),
  lmfit008/156's fixture strip (2.4%), lmfit044's area (2.3%), and the two-triangle cell at (-48,8,40) (2.0%, mean -16: map1P's
  1381 face where lmfit125 is blocked by vol01:018 tecf_shal01).
- Not tried (no clear evidence yet, and outside the time): splitting lmfit011 or lmfit008/lmfit156 into two softer lamps (map1P's
  fixture-strip idea); a bluish lamp for the 1381 face. The 1381 face lies ~40 units from pad 0, but any lamp there would need the
  pad-range check above.
- Model weight choice decides the vertex-lit trade: wv=0.5 (cand1) gains by triangle and map 15 but its vertex-lit gain is only
  rounding; wv=2.5 (cand2) gives a real vertex-lit gain (touched rows 2.947 -> 2.895) for 0.0045 by triangle.

## Files
candN/we02multi02.txt, candN/verify.txt (full forecast), candN/kcheck.txt (byte checks + per-lamp changes). try/<tag>/ holds every tried data file, verify.txt and, for kopt
results, the .choice log. runs/ holds the kopt logs (o1, o1v, o1t, o2, o2v, s1) and the pert lights files.
