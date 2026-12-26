# agentA tools (we05 copies/adaptations of we06 agent12's)
- tools/fsim.py, fsim2.py: Python packer, now with per-volume lumel/page (we05: vol1/3 1.1, vol4/5 2.2; pages 256x128, 1024x512, 1024x1024, 1024x512). Reproduces lmpack exactly on base and all candidates.
- tools/rseq.py (slow DFS) / tools/rseqf.py (numpy) + rchart.py: retail chart order. Vol 4 replay is ambiguous; rchart_v4.pkl is a greedy order (2 charts left at the end: 13:19f and 14:350f+351f really go into earlier holes).
- tools/rsets.py: retail chart sets (unordered).
- tools/local.py: fast local evaluator (neighbours/charts for a material group only, ~10 ms). Groups must include cross-volume partners: vol03 mat14 shares edges with vol04 mat12, vol03 mat20 with vol04 mat18.
- tools/lex.py, pairs.py, fbloc.py: exhaustive/pair searches of F order, B order, back rotations, forms on the local objective (chart sets matched).
- tools/bperm.py, bperm2.py, mv2.py, mvF.py, mvfb.py, autofix.py: searches scored by the full packer (first off-place chart, then count).
- tools/w05.py: writer. Maps each front to its compiled twins by geometry (/home/user/work/we05/sim/ct_retail.txt); fronts take the material's first token positions in the new order, other twins after; "#! backs volNN m" with segment name = lmpack vol (vol03 = compiled 2).
- tools/mk.py outdir state.pkl...: write + build + lmpack.
Findings: retail's back-chart joins (e.g. vol03 14: 2b+33b) cannot form with backs in the front order under lmpack's 3-neighbour cap; they need a back order different from the front order ("#! backs"). Back order searches then fix the chart sequence.
