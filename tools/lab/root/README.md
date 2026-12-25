# root: the mesh work's shared scripts (`Output\meshwork`)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

- Scoring: `masked2.py` (a rebuilt mesh against retail with uninitialised memory masked) and its earlier states, `masked.py`, `fine.py`, `fine2.py`, `rawcmp.sh`.
- Runs: `run_inc*.sh` (matched meshes replayed, the rest searched), `run_oNN.sh` (full runs), `round*.sh`, `mbuild*.sh` (a build in a worker's pasm;
  `mbuild_dbg.sh` under `..\dbgrun`).
- Looking: `classify.py`, `clus.py`, `colldump.py`, `gaps.py`, `liststat.py`, `within.py`.
- `*_b6.cs`, `*_b7.cs`, `*_b8.cs`: source files as of those early builds.
