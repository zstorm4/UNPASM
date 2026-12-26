# agentL (we02multi02 vol 1, also 8/9/10): method, tools and findings (Dec 23)

Tools in tools/ (copied from agentF/tools and extended; run from this folder; committed -> base).
- bld.sh dir: build dir/store with /home/user/build/lmtools (brief's build), lmpack -check with lmtools-main (check.txt),
  lmtools-pk -out (pkx.csv). mk.py outdir states..: merge states, write (w02), build.
- w02.py: now takes the "#! apetris -turn" material and index from premap2.pkl (premap2.py: geometry -> material and
  pre-order index of the no-order build noord/, copied from agentF). In vol 1 the no-order material of lmpack 1.13 is 11.
- eng.py additions: DUPSTRICT=1 (each master copy position of a duplicated triangle used once), BOXCHK=v[,v] (a chart
  only counts as at place if its box (x,y,w,h) is one of retail's boxes from tools/rseq_v<v>.pkl), BOXDUP=1 (skip that
  box check for charts that hold a geometric duplicate). fsim.pack records box sizes (pack.wh).
- canon.py: the build gives geometric twins (same corners, rotated) their order tokens in base order, so the earlier
  position always holds the lower base label. canon() applies this to a state; the simulator then equals lmpack.
  Searches that move twins must evaluate canonical states (cand2 was rebuilt that way: sim 10069 = lmpack 10069).
- fix47.py: the vol 1 chart-47 fix. cons.py..cons5.py: constructive frontier search (next chart = a retail group whose box
  the current skyline puts at its retail spot; seed moves, turns of two-sided fronts, free single moves, fix-chart
  rounds, KEEP=1 = no base placement lost). blk.py / blkc.py: retail groups as blocks at the frontier (singles, pairs,
  twin-including blocks, shuffled member orders). x6c.py: shuffled block at a given chart's seed (canonical).
  x7c.py: a block at every position. fixleft.py / fixleftc.py: leftovers next to group mates and partners.
  Diagnostics: fr.py, fr2.py, x_s.py, when.py, where.py, elinks.py, edq.py, nbq.py, lost.py, ev.py, fromb.py.
- runs/: search states and logs. cand1/state.pkl, cand2/state.pkl (cand2 = runs/cand2final.pkl).

Findings
- Vol 1 chart 47 was not a 3-link problem. agentF's retail sequence had charts 47/48/51 in an order the skyline can't tell
  apart. Retail actually builds the big chart {4:125,130-134,12:0-1,28:0-15} first, seeded at 4:130: 4:142 then fails
  the normal test against 4:130 (dot 0.86), so the 4:125-4:142 link no longer matters. Then {4:141-145}, then
  {4:124,126,127}, then {4:128,129}. Material 4 order ...123,130,125,131-134,141-145,124,126,127,128,129,... places
  charts 0-64; the frontier search then ran to chart 329.
- Vol 1 two-sided material (lmpack 13; 8 faces): retail packs the backs of 0, 1, 6, 7 first. "#! apetris -turn vol01 11
  4,5,6,7" with the default back order gives retail's 12 charts (an explicit "#! backs" order 0,1,6,7,2,3,4,5 gives the
  same placements, so it was left out). No nofold/orderwind needed. The other two-sided materials (36, 42) come after
  material 14 and were not reached.
- Material 14 (483 fronts) has 24 pairs of geometric twins. Retail puts both copies of a twin pair at the same texels
  (same chart) except 265/266 copies, which sit in two charts. The rseq groups split twins into "phantom" groups, and some
  rseq boxes are wrong where extra copies widen a chart (the 337-360 chart is 72 wide, not 68). The pack-order replay is
  also ambiguous here (retail builds {361-390} before {112-135}: 14:134 always links 14:366).
- Twin overshadowing: when two twins share an edge with a chart member, the member's link slot ends on the later copy,
  so the earlier copy can only join its chart as that chart's seed. Because the build always puts the lower label first,
  this is fixed: e.g. 14:354 joins its chart only as the seed (done in a test, runs/x9a.pkl, frontier unchanged), and
  14:104 / 14:110 / 14:111 are the open case: their charts ({104-109} box and {110,111,136-159} box) pull each other in
  through 106-110 (normal 1.0) whichever is seeded first. That is where cand2 stops (chart 363 = leftover 14:104).
  Next step: an order in which the {104-109}+twins chart takes 106-109 before 110 is reached (or 110's chart first with
  106 excluded); x6c/x9 tests in runs/ show the tried orders.
- Vols 8 and 10: cons5 with KEEP and the box check stops at once (vol 8 chart 68, vol 10 chart 34; agentF's partial
  states runs/f_c2_810.pkl). Both are duplicate-heavy: retail splits twin copies across charts (e.g. vol 10 mat 4 twins
  4:1-18 / 4:40-45), which the twin overshadowing above makes hard. Vol 9 not attempted. No candidate changes them.
- Losses: every accepted state was checked with lmpack semantics (nearest master copy); the two lucky base placements
  14:110/111 were kept in cand2 by putting them at position 106 of material 14 (runs/x7a.pkl).
