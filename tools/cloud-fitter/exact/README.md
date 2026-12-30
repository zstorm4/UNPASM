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
- `enc` - for a wrong block, which texel's light has to change, in which colour and by how much, for the encoder to write retail's bytes, and the smallest lamp move that does it. When one texel is not enough it tries the whole block, then several texels together. `./enc scene.bin lights aid ret [levels, 1.5] [lamps shown, 3] < blocks`: a line a block (`p1 170,127`), nothing for every wrong block; `ENC=file` also writes the ranges for scripts.
- `join.py`, `brk.py`, `dtx`, `vres` - merge lists, see what a move breaks, compare two lists, vertex colours.

## The baked colours (vertex-lit faces and placed objects)

Pages can be byte-equal while these are still a step off, because the page compression hides small light errors. Finish a world on both. They are also the better measure: they aren't compressed, so each one pins the lamps to a few thousandths.

`vr.csv` (vertex-lit) and `or.csv` (placed objects) in the solver's folder hold a line a vertex: texture (objects: `mesh#number`), place, normal, retail's bytes, one of our own bakes' bytes. They come from `lmtools lmverts` and `lmobj` on both masters. `BAKED=<lights of that bake>` lets the tools leave out vertices the model can't reproduce, `ALLV=1` keeps the lamp fixtures. `cmpc.py` counts a real bake against retail, `vcmp` the model against a real bake.

1. Lamps first: right kind (campaign radius, colour, strength), right set. `vgn` solves places, strengths or colours by least squares, `vgs` moves rigid sets.
2. Then `lpp.sh`. It writes every colour as a range (retail's byte), finds the smallest set of lamp moves that meets them all by linear programming, checks the pages, adds what broke as limits (a texel that must not move past a value, a shadow edge a lamp must not cross) and solves again. It usually settles in 3 to 6 rounds. Example: `ALLV=1 BAKED=../h57.lights PW=2 VW=1 TAG=a ./lpp.sh in.lights out.lights .1 .002 9 in.lights lr dtqrw`. It needs numpy and scipy.
   - Start from a list whose page blocks are all right. Run one group of lamps at a time, then again from its own result (moves over about .1 aren't quite linear).
   - `alts.py` and `greedy.py` show which shadow edges cost the most when it stalls.
3. `vlist` lists the colours still wrong, `vwho` and `twho` the lamps at a vertex or texel and how small a move flips them.

If the last few colours clash however the lamps move, distrust the model first: on we08 the clash came from the vertices' own bounce (below).

What made the model exact: the ray distance worked out in double, pasm's own box tree (some rays slip along edges), the raster's edge position kept in double (found by the first cloud fitter on we05). For colours: the vertices have a bounce of their own. The brightest vertex-lit corner (often a lamp's own cover plate) shines once on the corners that see it from behind.

The bounce takes its distance from the processor's rough root and reciprocal (`rcpss` of `rsqrtss`), not exact ones. It only shows where the bounce is strong: on we01, up to 180 levels, it was 224 of the 233 bytes between the model and a real bake.

What made we08 exact: the campaign level's own lamps with every number copied (radius 39.9999924 isn't 40), then hand-placed lamps solved from shadow edges.

## Campaign worlds and guessed meshes

Found on Comm 1 and Comm 2, checked against real bakes:
- Placed objects must come from pasm's own `.ape` files (`UNPASM_LOCAL`), every level of detail and undrawn material included, two-sided triangles twice. Some have lightmap pages of their own (`lmobjpages`, given the scene file as its last argument), and the one bounce may start there. Copies of one mesh are not all laid out alike: pasm moves each into the world and back in floats, and links its edges with everything else in the world, so make the pages again after changing a mesh.
- Pages are finished (grow, blur) at their real size, not at 1024.
- A ray's place in the box tree is worked out in double. Rays straight up were wrong before.
- `vel` (`vel.h`) gives the baked colours: each triangle corner in pasm's order is a point, and a corner close to an earlier point takes that point's light. Comm 1: none of 16,107 vertex colours off.

A mesh the master lacks (a pickup) still decides bytes far away from it: pasm cuts its ray tree at the mean of all triangles, and rays that run exactly along an edge slip past or not by where the cuts fall. To find how many triangles such a mesh had:
- `fragile` lists the rays that hang on the tree, `verdict` asks retail's bytes which of them are lit.
- `ngrid` tries triangle counts for two meshes at once (`WANT=<verdict's file>`). Several worlds together leave a narrow range.
- `putmesh.py` puts another shape in a scene, `chk` counts the decided rays it gets wrong.

## Textures pasm can't find
A see-through texture outside the folders the lightmapper searches (`TGA/Levels/MULTIPLAYER`: we01's grilles, nets and wall art) is never loaded, and pasm goes on with what the stack held: lamps, suns and the bounce pass whole, the sky is stopped. `SceneDump.cs` writes 2 for such a triangle, `bake.h` does the rest (we01: 234,744 bytes off without it, 2,093 with it, a bake 1,966). `LMTEX=file` lists every triangle's volume, material, place and texture.

## Triangle order (order/)
Which triangle owns a shared texel, who is a neighbour and where the ray tree is cut hang on the order the source's triangles stood in. `order/` finds that order without changing the compiled mesh. we04: 785 bytes off to 14 in a pasm bake. See `order/README.md`.
