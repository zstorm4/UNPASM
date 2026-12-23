# agentE (we04multi04) tools and findings
Copied from /home/user/work/we08/swarm/agentB/tools and adapted to we04 (tools/ unless noted). Base = current data file built in
committed/ (lmpack 15260). fsim reproduces lmpack exactly on the base and on every candidate built.
- fsim.py: we04 lumel f32(0.1f*13) = 1.3000000715 for all volumes (no doubling), pages 512x512 (vols 2, 5: 1024x512); STRICT check
  = the charts must not fit the next smaller page (512x256, resp. 512x512).
- ct_retail.txt (orderdiag retail -ct, identical to work/we04/ct.txt), cmap.py -> cmap.pkl: lmpack (vol, mat) = compiled
  (vol-1).(mat-1).  apemap.py -> apemap.pkl: "#! apetris" triangle index = rank of the triangle's first compiled twin (pre-order
  decompiled index); checked by builds (vol 2 idx 4 = lmpack front 10).  apetris material = lmpack mat - 1, "#! backs" material =
  lmpack mat, "#! nofold volNN:MMM" = compiled numbering.
- w04.py: writer (w08 + "#! apetris -turn" toggled against the existing line, "-flip"/late "-turn" lines for corner forms 2-4,
  "#! backs" before the first order line, unfolded twins picked by winding, WIND option for "#! orderwind").  mk.py / mkw.py:
  write + build + lmpack (mkw adds extra lines and rewrites the two-sided orders by winding).
- rseqf.py (replay), rseqd.py / rseqt.py (replay with materials monotone and, for a two-sided material, back-only charts after
  every front chart; rseqt takes a turn set), rseqc.py (flood-checked replay on a candidate's own links, records each chart's
  seed), rchart.py, rcv.py (one-sided materials of a volume in the flood-checked order, seed first: this finished vols 2, 4, 5
  and most of vol 1), retord.py (plain retail chart order), rc1.py.
- tsearch.py / tsearch_lcs.py (two-sided: turns from the prefix rule, front order, back order + rotations, corner forms;
  LCS objective), tgreedy.py, tblock.py, tsteep.py (other two-sided searches, weaker), osearch.py / gsearch.py / ogreedy.py
  (one-sided corner forms and positions on a volume-wide local evaluator), vsearch.py / vs3.py / minim1.py / minimf.py (vol 1
  slivers; minimise forms), tshow.py / tlinks.py / tl2.py / diag1.py / nbdump.py (diagnostics).
Findings:
- vol 1 chart 3 (slivers 1:26-29, 87, 88; the old "map 0" wall): fixed by moving 26-31, 46 after 47-71 and 87, 88 before 48/49,
  plus one corner rotation of 46 (turn+flip); no rotation alone fixes it.
- Two-sided materials (20 fronts, the same object in vols 1-6): retail packs some backs before fronts. With a fronts-first layout
  ("#! backs") it works when the right pairs are turned (the face retail packs first is the front): vols 2, 4, 5. vol 5 needed a
  constrained replay (rseqt) because the plain replay put two single back charts early (ambiguous).
- vols 1, 6 (and 3): a turned 4-triangle group needs its backs to form a chart, impossible with fronts-first under the 3-link cap
  (own-front links fill the backs). Unfolding the material ("#! nofold", both faces as source triangles in any order) plus
  "#! orderwind" (so each face takes the token with its own winding) gives retail's charts exactly (vols 1, 6 full).
- Diag caution: diag1.py's retail-group labels are wrong once a volume's order changes (row mapping by position).
- vol 3 (open): unfolded base in nfw/ (nfb = c4 + nofold of vols 1, 3, 6, vol 3 turn line removed); og3.pkl reaches chart 416;
  next: a replay constrained by our links that is allowed to reorder the material's charts (as rseqt did for vol 5).
Folders: committed/ (base build), c4/ (= cand2), nfb2 + nfw2/ (orderwind base, c5 = cand1), nfb + nfw/ (unfolded vols 1/3/6 tests).
