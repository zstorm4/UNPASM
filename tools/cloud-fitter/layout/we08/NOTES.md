# agentB (we08multi08) tools and findings
Copied from /home/user/work/we05/swarm/agentA/tools and adapted to we08 (all in tools/ unless noted):
- fsim.py: per-volume lumel/page for we08 (vol1 2.0 1024x512, vol2 1.0 1024x1024, vol3 1.0 1024x512, vol4 1.0 1024x1024) and a
  STRICT check (default on): a volume scores -2 when its charts would also fit at the smaller lumel/page pasm tries first
  (vol1: lumel 1.0 at 1024x1024, or 512x512 at 2.0). Reproduces lmpack on the base (1861/2503/426/626).
- w08.py: writer (w05.py with we08's compiled material numbering vol.(mat-2) and ct_retail.txt from work/we08/sim, and it keeps
  every untouched order token byte-identical, so a diff shows only the moved triangles).
- mk.py outdir state.pkl...: write + build + lmpack (bld.sh).
- rseqg.py: rseqf with leftovers kept (for vol2, whose last 2 retail charts sit in holes). relocate.py (top folder): where a
  retail chart can move in the sequence with the whole replay still exact.
- rseqc.py: retail chart order replay that only places a chart when some seed among its members floods (with our neighbour links,
  over triangles not yet taken) to exactly retail's chart, with seed materials in order; rchart.py then puts that seed first.
  This is what fixed vol1 (retail packs 5:38 alone though it links to 5:55: retail's {54,55,56,..} chart can come first).
- ret1.py (top folder) vol out.pkl: every material of the volume in that retail chart order -> state.
- marg.py secs out.pkl: relocates vol1 charts among the orders that keep every lumel-2 placement and flood exact, to raise the
  height the same order needs at lumel 1.0 (it must stay over 1024 so that pasm still doubles vol1 twice, see notes r4-d).
- hgt.py, diag.py, diag2.py, nbq.py, viol.py, mlinks.py, wind.py, mvone.py, v2fix.py: diagnostics / small searches (top folder).
Findings:
- we08 has no two-sided materials (no backs), and every front's winding matches retail's compiled winding: no apetris lines needed.
- vol2: retail's last two single-triangle charts 2.18.0.449 and 2.18.0.656 belong earlier in the material (holes); 449 has to come
  after its neighbour's chart seed (else it takes it).
- vol1: with retail's chart order and per-chart seeds all 4296 sit at retail's texels. The same order needs only 1026 rows at
  lumel 1.0 (base 1040, the plain retail order 959 = would fit and pasm would not double).
- Candidates: cand2 = vol1 seeded retail order (marg1.pkl sequence, lumel-1.0 height 1056) + vol2 fix: 7856/7856.
  Longer marg runs (marg2/3) only reached 1059/1057.
- State pickles: v2b.pkl (vol2 fix), ret1_c.pkl (vol1, cand1), ret1m.pkl (vol1, cand2/3); sequences tools/rseq_v1_c.pkl,
  marg1.pkl (= tools/rseq_v1.pkl now).
