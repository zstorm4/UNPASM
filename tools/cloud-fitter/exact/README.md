# Exact lightmap solver

A model of pasm's lightmap bake that gives pasm's own bytes, and the tools that move lamps until they are retail's. It took we08 from 72,698 bytes off to the last blocks. pasm itself, its source and any retail files are not included.

- `bake.h`, `model.h`, `tga.h`, `local.h`, `vert.h`, `wide.h` - the model: raster, rays, light strength, sky, one bounce, grow and blur, floor. It needs an Intel processor (pasm uses `rcpss` and `rsqrtss`, whose tables differ on AMD). The compression step is pasm's own: `model.h` calls a small program, `dxt32`, that runs the compressor of a local `pasm.exe`. It is not here.
- `scene/` - `SceneDump.cs`, the lmtools command that writes a world as the solver reads it. `setup-world.sh <world> <folder>` prepares a world and prints its score, which must equal the control bake's bytes off.

Tools (`../scene.bin <lights> ../base/<world>.aid ../ret` first, `cnt` has its own order):
- `cnt` scores light lists. `ml` and `left.sh` list the wrong blocks (`/tmp/ghost.txt`: blocks only the model gets wrong).
- `evo` moves lamps together from far off. `resid` and `rate` show where the errors are.
- `anneal` (in rounds: `ann.sh`) - the last few thousand bytes. It watches only blocks that are wrong or that a trial ever broke, a few hundred moves a second. Run one group of lamps at a time.
- `tog` - for a wrong block, which lamps must or mustn't be seen at which texels for it to equal retail. `wh` shows the shadow edges there. When demands on one lamp clash, another lamp is the one to move.
- `want` - moves of one lamp that meet a list of such demands. `tries` scores a list of moves over the whole level.
- `sens` and `anneal`'s `PULL` - for a texel that sits on a rounding edge.
- `join.py`, `brk.py`, `dtx`, `vres` - merge lists, see what a move breaks, compare two lists, vertex colours.

What made the model exact: the ray distance worked out in double, pasm's own box tree (some rays slip along edges), the raster's edge position kept in double (found by the first cloud fitter on we05).

What made we08 exact: the campaign level's own lamps with every number copied (radius 39.9999924 isn't 40), then hand-placed lamps solved from shadow edges.
